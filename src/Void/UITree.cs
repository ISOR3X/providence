using UnityEngine;
using Verse;
using Void.Native;
using static Void.Native.NativeMethods;

namespace Void;

public class ScrollState
{
    public Rect VisibleRect;
    public Vector2 pos;
}

/// <summary>
///     A tree of UI nodes, laid out by <c>void_native</c>.
///     <para>
///         <see cref="Build" /> only describes the frame into <see cref="Frame" />. <see cref="Draw" /> hands that
///         description over in a single native call, which diffs it against the previous frame, lays it out when
///         anything changed and writes back one rect per node. Drawing is then a loop over the frame.
///     </para>
///     <para>
///         IMGUI calls a window once per event, several times a frame. The tree is built once per frame and reused
///         by the frame's other events, and the Layout event is skipped altogether: nothing here uses GUILayout.
///         A change made while handling an event (a click) therefore shows up the next frame.
///     </para>
/// </summary>
public unsafe class UITree : IDisposable
{
    internal readonly FrameBuffer Frame = new();
    internal readonly NodeTable Nodes = new();

    /// <summary>The scroll views currently open while drawing: the index at which each closes, and its state.</summary>
    private readonly List<(int end, int order, ScrollState state, WheelGuard guard)> _openScrollViews = [];

    /// <summary>
    ///     The nodes with an after-callback whose subtree is being drawn: the index at which each ends, its rect, and
    ///     whether the mouse was hidden from it. <c>order</c> is shared with <see cref="_openScrollViews" />, to tell
    ///     which of the two opened last.
    /// </summary>
    private readonly List<(int end, int order, Action<Rect> hook, Rect rect, bool masked)> _openAfters = [];

    /// <summary>How many times the tree was built, so a rebuild within a frame is not mistaken for the same build.</summary>
    private int _buildCount;

    /// <summary>The frame (<see cref="Time.frameCount" />) the tree was last built in.</summary>
    private int _builtFrame = -1;

    private bool _disposed;

    /// <summary>
    ///     Whether an input event was handled since the last build. IMGUI sends several events in a frame (Layout, input,
    ///     Repaint) but a build is only repeated within a frame after one of these: the callbacks of a build hold the
    ///     values it was given, which an input event can change, so the events after it need a fresh build.
    /// </summary>
    private bool _inputSinceBuild;

    /// <summary>The area and build the layouts in <see cref="Frame" /> were computed for, to reuse them if neither changed.</summary>
    private (Rect rect, float availableHeight, int build)? _laidOutFor;

    private VoidTree* _native = void_tree_new();

    private float _rootHeight;

    /// <summary>How many times the tree was built so far, so a caller can tell whether a call to Build did anything.</summary>
    internal int BuildCount => _buildCount;

    /// <summary>Nodes in the most recently built frame.</summary>
    public int NodeCount => Frame.Count;

    /// <summary>Whether the most recent native call recomputed layout, rather than reusing the previous one.</summary>
    public bool LastFrameLaidOut { get; private set; }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        void_tree_free(_native);
        _native = null;
    }

    public void Build(Action<UIBranch> builder, Style? style = null)
    {
        // Once per frame, unless an input event came in since: see _inputSinceBuild.
        if (_disposed || (_builtFrame == Time.frameCount && !_inputSinceBuild)) return;

        Frame.Clear();
        Nodes.BeginFrame();

        var root = Frame.Open(NodeTable.Root, null, Nodes.Style(NodeTable.Root, style), null, 0);
        try
        {
            builder(new UIBranch(this, NodeTable.Root));
        }
        catch
        {
            // A half-built frame has unclosed nodes; draw nothing rather than send it.
            Frame.Clear();
            throw;
        }

        Frame.Close(root);

        // Nodes this build did not describe are gone, along with what was kept for them. The native side notices
        // the same by itself when it gets this frame.
        Nodes.Sweep();

        _builtFrame = Time.frameCount;
        _buildCount++;
        _inputSinceBuild = false;
    }

    public void Draw(Rect rect)
    {
        LayOutAndDraw(rect, rect.height);
    }

    /// <summary>
    ///     Draws with an unconstrained height and returns the height the content actually needed,
    ///     for windows that resize to fit their contents.
    /// </summary>
    public float DrawMeasured(Rect rect)
    {
        return LayOutAndDraw(rect, float.PositiveInfinity);
    }

    private float LayOutAndDraw(Rect rect, float availableHeight)
    {
        // Read before drawing: a callback can mark the event as used.
        var type = Event.current.type;
        if (_disposed || Frame.Count == 0 || type == EventType.Layout) return _rootHeight;

        if (_laidOutFor != (rect, availableHeight, _buildCount)) LayOut(rect, availableHeight);

        DrawNodes();

        if (CanChangeState(type)) _inputSinceBuild = true;
        return _rootHeight;
    }

    /// <summary>
    ///     Whether handling an event can change what the caller's values are, as opposed to events that only measure or
    ///     paint. Everything else counts: if a kind of event were missing from a list of inputs, its changes would not
    ///     show until the next frame.
    /// </summary>
    private static bool CanChangeState(EventType type)
    {
        return type is not (EventType.Layout or EventType.Repaint or EventType.MouseMove or EventType.Used
            or EventType.Ignore);
    }

    private void LayOut(Rect rect, float availableHeight)
    {
        FrameResult result;
        fixed (NodeRecord* records = Frame.Records)
        fixed (NodeOut* layouts = Frame.Layouts)
        {
            // The native side asks for the content of records while laying out: it is found through the frame.
            Measurer.Frame = Frame;
            try
            {
                Check(void_frame(_native, records, (uint)Frame.Count, rect.width, availableHeight, rect.x, rect.y,
                    layouts, &result), nameof(void_frame));
            }
            finally
            {
                Measurer.Frame = null;
            }
        }

        _laidOutFor = (rect, availableHeight, _buildCount);
        _rootHeight = result.root_height;
        LastFrameLaidOut = result.laid_out != 0;
    }

    private void DrawNodes()
    {
        var debug = VoidMod.Settings.drawDebug;
        _openScrollViews.Clear();

        // A blocker under the mouse hides the mouse from everything drawn before it, in two ways. Moving the mouse
        // away is what makes Mouse.IsOver false (hover), but GUI.Button and scroll views do not care where it is, so
        // clicks, drags and scrolling are also hidden by marking the event as used (see maskType below).
        // A control that is already being dragged keeps its mouse, or it would jump when the drag passes the blocker.
        var mouse = Event.current.mousePosition;
        var blockedUntil = GUIUtility.hotControl == 0 ? FindBlockerUnderMouse(mouse) : -1;
        var blocking = blockedUntil > 0;

        // Controls also ignore an event that is already used, which does not depend on where they think the mouse is.
        // Painting needs the real type, so only the events that click, drag or scroll are changed.
        var type = Event.current.type;
        var maskType = type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel;
        if (blocking)
        {
            Event.current.mousePosition = new Vector2(-10000f, -10000f);
            if (maskType) Event.current.type = EventType.Used;
        }

        _openAfters.Clear();
        var order = 0;

        // Closes the scroll views even if a draw callback throws, so IMGUI's clip stack stays balanced.
        try
        {
            for (var i = 0; i < Frame.Count; i++)
            {
                // The blocker itself and what follows it are above everything blocked. Only possible to undo at the top
                // level: inside a scroll view the mouse is in that view's coordinates, not the ones we saved.
                if (blocking && i >= blockedUntil && _openScrollViews.Count == 0)
                {
                    Event.current.mousePosition = mouse;
                    if (maskType) Event.current.type = type;
                    blocking = false;
                }

                // Close the scroll views whose content ended before this node, and run what comes after those nodes.
                CloseScopes(i);

                var layout = Frame.Layouts[i];
                var rect = new Rect(layout.x, layout.y, layout.width, layout.height);

                // Inside a scroll view, skip nodes that are scrolled out of sight, along with their children.
                if (_openScrollViews.Count > 0 && !_openScrollViews[^1].state.VisibleRect.Overlaps(rect))
                {
                    i = (int)Frame.Records[i].subtree_end - 1;
                    continue;
                }

                Frame.Draws[i]?.Invoke(rect);
                if (debug) Widgets.DrawRectFast(rect, Color.red with { a = 0.25f });

                // Before the scroll view of the same node, which then closes first: this node's own scrolling is
                // inside it, so what runs after it is outside that.
                if (Frame.DrawsAfter[i] is { } after)
                    _openAfters.Add(((int)Frame.Records[i].subtree_end, order++, after, rect, blocking));

                if ((layout.flags & (NODE_SCROLL_X | NODE_SCROLL_Y)) != 0)
                {
                    var state = BeginScrollView(Frame.Records[i].key, rect, layout, out var guard);
                    _openScrollViews.Add(((int)Frame.Records[i].subtree_end, order++, state, guard));
                }
            }

            CloseScopes(int.MaxValue);
        }
        finally
        {
            for (var i = _openScrollViews.Count - 1; i >= 0; i--) EndScrollView(_openScrollViews[i].guard);
            _openScrollViews.Clear();
            _openAfters.Clear();
            if (blocking)
            {
                Event.current.mousePosition = mouse;
                if (maskType) Event.current.type = type;
            }
        }

        // Closes what ended at or before `upTo`, innermost first: a scroll view ends, or a node's after-callback runs.
        // The one opened last is the innermost, whichever kind it is.
        void CloseScopes(int upTo)
        {
            while (true)
            {
                var view = _openScrollViews.Count > 0 && upTo >= _openScrollViews[^1].end;
                var hasAfter = _openAfters.Count > 0 && upTo >= _openAfters[^1].end;
                if (!view && !hasAfter) return;

                if (!hasAfter || (view && _openScrollViews[^1].order > _openAfters[^1].order))
                {
                    EndScrollView(_openScrollViews[^1].guard);
                    _openScrollViews.RemoveAt(_openScrollViews.Count - 1);
                    continue;
                }

                var (_, _, hook, rect, masked) = _openAfters[^1];
                _openAfters.RemoveAt(_openAfters.Count - 1);

                // The node was drawn with the mouse hidden by a blocker that has since been passed (it is inside the
                // node): hide it from this too, as it was from the node.
                var hide = masked && !blocking;
                var current = Event.current;
                var position = current.mousePosition;
                var currentType = current.type;
                if (hide)
                {
                    current.mousePosition = new Vector2(-10000f, -10000f);
                    if (maskType) current.type = EventType.Used;
                }

                try
                {
                    hook(rect);
                }
                finally
                {
                    if (hide)
                    {
                        current.mousePosition = position;
                        if (maskType) current.type = currentType;
                    }
                }
            }
        }
    }

    /// <returns>
    ///     The index of the last input-blocking node whose rect holds the mouse, or -1. Nodes before it are drawn blocked.
    /// </returns>
    private int FindBlockerUnderMouse(Vector2 mouse)
    {
        var found = -1;
        foreach (var index in Frame.Blockers)
        {
            var l = Frame.Layouts[index];
            if (index > found && new Rect(l.x, l.y, l.width, l.height).Contains(mouse)) found = index;
        }

        return found;
    }

    /// <summary>
    ///     Opens a scroll view for a scrolling node. Its children were laid out relative to its content, which is the
    ///     coordinate space inside the scroll view.
    /// </summary>
    private ScrollState BeginScrollView(ulong key, Rect rect, NodeOut layout, out WheelGuard guard)
    {
        var scrollX = (layout.flags & NODE_SCROLL_X) != 0;
        var scrollY = (layout.flags & NODE_SCROLL_Y) != 0;
        var state = Nodes.Upsert(key, "scroll", () => new ScrollState());

        var viewRect = new Rect(0f, 0f,
            scrollX ? layout.content_width : layout.width - layout.scrollbar_width,
            scrollY ? layout.content_height : layout.height - layout.scrollbar_height);
        var visibleWidth = rect.width - layout.scrollbar_width;
        var visibleHeight = rect.height - layout.scrollbar_height;

        // IMGUI scroll views take the wheel whenever the cursor is over them, even at the end of their range, which
        // traps the wheel inside a nested view. A nested view that cannot move that way, or that is crossed in the
        // middle of the outer view's scroll gesture, hides the event (as Used) until it is closed, so it reaches the
        // enclosing view instead. The outermost view takes the wheel and starts the gesture latch.
        guard = default;
        var current = Event.current;
        if (current.type == EventType.ScrollWheel && rect.Contains(current.mousePosition))
        {
            var nested = _openScrollViews.Count > 0;
            var canScroll = CanScroll(current.delta, scrollX, scrollY, state.pos, viewRect, visibleWidth, visibleHeight);
            if (nested && (WheelLatch.Active || !canScroll))
            {
                guard = new WheelGuard { Restore = EventType.ScrollWheel, Masked = true };
                current.type = EventType.Used;
            }
            else if (!nested)
            {
                guard = new WheelGuard { Restore = EventType.ScrollWheel, Latch = true };
            }
        }

        Widgets.BeginScrollView(rect, ref state.pos, viewRect);
        state.VisibleRect = new Rect(state.pos.x, state.pos.y, visibleWidth, visibleHeight);
        return state;
    }

    private static void EndScrollView(WheelGuard guard)
    {
        // Still unused here means no nested view took it, so this outermost view is about to.
        if (guard.Latch && Event.current.type == EventType.ScrollWheel) WheelLatch.Touch();
        Widgets.EndScrollView();
        if (guard.Masked) Event.current.type = guard.Restore;
    }

    private static bool CanScroll(Vector2 delta, bool scrollX, bool scrollY, Vector2 pos, Rect viewRect, float visibleWidth,
        float visibleHeight)
    {
        const float epsilon = 0.5f;
        // A positive wheel delta scrolls toward the end.
        var y = scrollY && delta.y != 0f &&
                (delta.y < 0f ? pos.y > epsilon : pos.y < viewRect.height - visibleHeight - epsilon);
        var x = scrollX && delta.x != 0f &&
                (delta.x < 0f ? pos.x > epsilon : pos.x < viewRect.width - visibleWidth - epsilon);
        return x || y;
    }

    private struct WheelGuard
    {
        /// <summary>
        ///     The event type to put back once a view that hid the wheel is closed.
        /// </summary>
        public EventType Restore;

        public bool Masked;

        /// <summary>
        ///     This is an outermost view the wheel is over; it starts the latch if it ends up taking the event.
        /// </summary>
        public bool Latch;
    }
}