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
    private readonly List<(int end, ScrollState state, WheelGuard guard, bool masked)> _openScrollViews = [];

    /// <summary>Scratch stack of <see cref="HitTest" />: where each open ancestor's subtree ends, and the offset and clip it gives its children.</summary>
    private readonly List<(int end, Vector2 offset, Rect clip)> _hitStack = [];

    /// <summary>The nodes with something to do with the mouse that the mouse is over, topmost first, and where they are on screen. See <see cref="HitTest" />.</summary>
    private readonly List<int> _hits = [];
    private readonly List<Rect> _hitRects = [];

    /// <summary>Scratch list of <see cref="HitTest" />: the same nodes, bottom first, before the ones hidden are dropped.</summary>
    private readonly List<(int node, Rect rect)> _candidates = [];

    /// <summary>The nodes in <see cref="_hits" /> are the ones whose mark is the current stamp, so looking one up costs nothing.</summary>
    private int[] _hoverMark = new int[64];
    private int _hoverStamp;

    /// <summary>Scratch stack of <see cref="Resolve" />: where each open ancestor's subtree ends, and its text style.</summary>
    private readonly List<(int end, TextStyle text)> _textStack = [];

    /// <summary>The node a click began on, until the mouse is released: a click is a press and a release on the same node.</summary>
    private (ulong key, uint generation, MouseButton button)? _pressed;

    private static int _created;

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

    /// <summary>Tells trees apart where their nodes would otherwise share a name, such as IMGUI control names.</summary>
    internal int Id { get; } = ++_created;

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

        var root = Frame.Open(NodeTable.Root, null, style, null);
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
        Resolve();

        // Nodes this build did not describe are gone, along with what was kept for them. The native side notices
        // the same by itself when it gets this frame.
        Nodes.Sweep();

        _builtFrame = Time.frameCount;
        _buildCount++;
        _inputSinceBuild = false;
    }

    /// <summary>
    ///     Finishes the nodes of a built frame, whose styles can change until then: works out each one's text style from
    ///     its parent's, registers its layout style and hashes what it measures.
    /// </summary>
    private void Resolve()
    {
        _textStack.Clear();
        for (var i = 0; i < Frame.Count; i++)
        {
            while (_textStack.Count > 0 && _textStack[^1].end <= i) _textStack.RemoveAt(_textStack.Count - 1);

            ref var record = ref Frame.Records[i];
            var style = Frame.Styles[i];
            var text = (_textStack.Count > 0 ? _textStack[^1].text : TextStyle.Default).With(style);
            Frame.Text[i] = text;
            record.style = Nodes.Style(record.key, style);

            if (Frame.Contexts[i] is { } context)
            {
                var resolved = context with
                {
                    fontSize = context.fontSize ?? text.Font, textWrap = context.textWrap ?? text.Wrap
                };
                Frame.Contexts[i] = resolved;
                record.measure_hash = Nodes.Measure(record.key, resolved);
            }

            if (record.subtree_end > i + 1) _textStack.Add(((int)record.subtree_end, text));
        }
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
        // clicks, drags and scrolling are also hidden by marking the event as used (see MouseMask).
        // A control that is already being dragged keeps its mouse, so it is not hidden then.
        var occluder = HitTest(Event.current.mousePosition);
        if (GUIUtility.hotControl != 0) occluder = -1;

        // Controls also ignore an event that is already used, which does not depend on where they think the mouse is.
        // Painting needs the real type, so only the events that click, drag or scroll are changed.
        var type = Event.current.type;
        var maskType = type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel;
        var mask = new MouseMask(maskType);

        // Closes the scroll views even if a draw callback throws, so IMGUI's clip stack stays balanced.
        try
        {
            for (var i = 0; i < Frame.Count; i++)
            {
                // Unity works out the mouse again from its own when a clip is pushed or popped (a scroll view begins or
                // ends), which also throws away a hidden mouse. So the mask is lifted before the clip changes and put on
                // again for each node, from what the mouse is in the clip it is drawn in.
                mask.Lift();

                // Close the scroll views whose content ended before this node.
                CloseScopes(i);

                var layout = Frame.Layouts[i];
                var rect = new Rect(layout.x, layout.y, layout.width, layout.height);

                // Inside a scroll view, skip nodes that are scrolled out of sight, along with their children.
                if (_openScrollViews.Count > 0 && !_openScrollViews[^1].state.VisibleRect.Overlaps(rect))
                {
                    i = (int)Frame.Records[i].subtree_end - 1;
                    continue;
                }

                // Everything before the blocker is under it, including the nodes the blocker is inside of. The blocker
                // itself and what follows it are above everything blocked.
                var masked = i < occluder;
                mask.Set(masked);

                Frame.Draws[i]?.Invoke(rect);
                if (Frame.Inputs[i].Flags != Interact.None && _hoverMark[i] == _hoverStamp && type == EventType.Repaint)
                    RunHover(i, rect);
                if (debug) Widgets.DrawRectFast(rect, Color.red with { a = 0.25f });

                if ((layout.flags & (NODE_SCROLL_X | NODE_SCROLL_Y)) != 0)
                {
                    mask.Lift();
                    var state = BeginScrollView(Frame.Records[i].key, rect, layout, masked && maskType, out var guard);
                    _openScrollViews.Add(((int)Frame.Records[i].subtree_end, state, guard, masked));
                }
            }

            mask.Lift();
            CloseScopes(int.MaxValue);
        }
        finally
        {
            mask.Lift();
            for (var i = _openScrollViews.Count - 1; i >= 0; i--)
                EndScrollView(_openScrollViews[i].guard, false);
            _openScrollViews.Clear();
        }

        // Back at the top: every scroll view is closed, so the mouse is where the nodes were hit tested. A vanilla
        // control drawn above has had its chance, and has used the event if it took it.
        DispatchClicks();

        // Closes the scroll views that ended at or before `upTo`, innermost first. The mouse is not hidden when this is
        // called.
        void CloseScopes(int upTo)
        {
            while (_openScrollViews.Count > 0 && upTo >= _openScrollViews[^1].end)
            {
                EndScrollView(_openScrollViews[^1].guard, _openScrollViews[^1].masked && maskType);
                _openScrollViews.RemoveAt(_openScrollViews.Count - 1);
            }
        }
    }

    /// <summary>
    ///     Hides the mouse from draw callbacks: moves it far away (hover) and marks mouse events as used (clicks, drags,
    ///     scrolling). It remembers what it replaced, and puts it back on <see cref="Lift" />. That is only right in the
    ///     clip that was current when it was set, so it has to be lifted before the clip changes.
    /// </summary>
    private struct MouseMask(bool maskType)
    {
        private bool _on;
        private Vector2 _position;
        private EventType _type;

        public void Set(bool on)
        {
            if (on == _on) return;
            if (!on)
            {
                Lift();
                return;
            }

            var current = Event.current;
            _position = current.mousePosition;
            _type = current.type;
            current.mousePosition = new Vector2(-10000f, -10000f);
            if (maskType) current.type = EventType.Used;
            _on = true;
        }

        public void Lift()
        {
            if (!_on) return;
            var current = Event.current;
            current.mousePosition = _position;
            if (maskType) current.type = _type;
            _on = false;
        }
    }

    /// <summary>
    ///     Works out which nodes with something to do with the mouse the mouse is over, as they are on screen: scrolled
    ///     by the scroll views they are in and cut off by them. They go into <see cref="_hits" /> topmost first (a node
    ///     drawn later is above one drawn earlier), and the walk stops at the first node that is occluded: whatever is
    ///     drawn before one of those is not under the mouse.
    /// </summary>
    /// <returns>The index of that occluding node, or -1.</returns>
    private int HitTest(Vector2 mouse)
    {
        _hits.Clear();
        _hitRects.Clear();
        _hoverStamp++;
        var last = Frame.LastInteractive;
        if (last < 0) return -1;
        if (_hoverMark.Length < Frame.Count) Array.Resize(ref _hoverMark, Math.Max(Frame.Count, _hoverMark.Length * 2));

        // Children of a scroll view are laid out in its content space (see NodeOut): they sit at the view's position
        // minus how far it is scrolled, and only the part inside the view is on screen. Other nodes add nothing.
        var stack = _hitStack;
        stack.Clear();
        stack.Add((int.MaxValue, Vector2.zero, new Rect(-1e7f, -1e7f, 2e7f, 2e7f)));

        _candidates.Clear();
        for (var i = 0; i <= last; i++)
        {
            while (stack[^1].end <= i) stack.RemoveAt(stack.Count - 1);
            var (_, offset, clip) = stack[^1];
            var l = Frame.Layouts[i];
            var screen = new Rect(l.x + offset.x, l.y + offset.y, l.width, l.height);

            if (Frame.Inputs[i].Flags != Interact.None && i > 0 && clip.Contains(mouse) && screen.Contains(mouse))
                _candidates.Add((i, screen));

            var end = (int)Frame.Records[i].subtree_end;
            if (end <= i + 1) continue;

            if ((l.flags & (NODE_SCROLL_X | NODE_SCROLL_Y)) == 0)
            {
                stack.Add((end, offset, clip));
                continue;
            }

            var pos = Nodes.Get<ScrollState>(Frame.Records[i].key, "scroll")?.pos ?? Vector2.zero;
            var view = new Rect(screen.x, screen.y, screen.width - l.scrollbar_width, screen.height - l.scrollbar_height);
            stack.Add((end, new Vector2(screen.x - pos.x, screen.y - pos.y), Intersect(clip, view)));
        }

        var occluder = -1;
        for (var k = _candidates.Count - 1; k >= 0; k--)
        {
            var (node, rect) = _candidates[k];
            _hits.Add(node);
            _hitRects.Add(rect);
            _hoverMark[node] = _hoverStamp;
            if ((Frame.Inputs[node].Flags & Interact.Occlude) == 0) continue;
            occluder = node;
            break;
        }

        return occluder;
    }

    /// <summary>Runs the hover and tooltip handlers of a node the mouse is over, where the node is drawn.</summary>
    private void RunHover(int index, Rect rect)
    {
        var handler = Frame.Inputs[index].Handler;
        if (handler == 0) return;

        var set = Frame.HandlerSets[handler - 1];
        set.Hover?.Invoke(rect);
        if (set.Tip == null) return;

        // Invoking the delegate itself would only give the last function's text.
        foreach (var tip in Delegate.EnumerateInvocationList(set.Tip))
        {
            var text = tip();
            if (text != null) TooltipHandler.TipRegion(rect, text);
        }
    }

    /// <summary>
    ///     Gives a press or a release of the mouse to the nodes under it, if nothing drawn took it. A click is a press
    ///     and a release on the same node, like a button's, and goes to the topmost node under the mouse that handles
    ///     clicks.
    /// </summary>
    private void DispatchClicks()
    {
        var current = Event.current;
        var type = current.type;
        if (type is not (EventType.MouseDown or EventType.MouseUp) || current.button is < 0 or > 2) return;

        var button = (MouseButton)current.button;
        if (type == EventType.MouseDown)
        {
            _pressed = null;
            // A control that was pressed before is being dragged, and keeps the mouse.
            if (GUIUtility.hotControl != 0) return;
            foreach (var node in _hits)
            {
                if ((Frame.Inputs[node].Flags & Interact.Click) == 0) continue;
                var key = Frame.Records[node].key;
                _pressed = (key, Nodes.Generation(key), button);
                current.Use();
                return;
            }

            return;
        }

        var pressed = _pressed;
        _pressed = null;
        if (pressed == null) return;

        var modifiers = current.modifiers;
        var clickCount = current.clickCount;
        var first = true;
        for (var k = 0; k < _hits.Count; k++)
        {
            var node = _hits[k];
            var flags = Frame.Inputs[node].Flags;
            if ((flags & Interact.Click) == 0) continue;

            // The topmost clickable node has to be the one the press began on, or there is no click. A node the click
            // goes on to (see Bubble) was not pressed.
            if (first)
            {
                var key = Frame.Records[node].key;
                if ((key, Nodes.Generation(key), button) != pressed.Value) return;
                first = false;
            }


            var l = Frame.Layouts[node];
            var click = new ClickEvent(new Rect(l.x, l.y, l.width, l.height), _hitRects[k], button, modifiers, clickCount);
            var handler = Frame.HandlerSets[Frame.Inputs[node].Handler - 1].Click;
            current.Use();
            handler?.Invoke(click);

            if ((flags & Interact.Bubble) == 0) return;
        }
    }

    private static Rect Intersect(Rect a, Rect b)
    {
        var x = Mathf.Max(a.xMin, b.xMin);
        var y = Mathf.Max(a.yMin, b.yMin);
        return Rect.MinMaxRect(x, y, Mathf.Max(x, Mathf.Min(a.xMax, b.xMax)), Mathf.Max(y, Mathf.Min(a.yMax, b.yMax)));
    }

    /// <summary>
    ///     Opens a scroll view for a scrolling node. Its children were laid out relative to its content, which is the
    ///     coordinate space inside the scroll view.
    /// </summary>
    private ScrollState BeginScrollView(ulong key, Rect rect, NodeOut layout, bool hideEvent, out WheelGuard guard)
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
        // A scroll view that is under a blocker still has to begin, but without taking the event.
        var typeBefore = current.type;
        if (hideEvent) current.type = EventType.Used;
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
        if (hideEvent) current.type = typeBefore;
        state.VisibleRect = new Rect(state.pos.x, state.pos.y, visibleWidth, visibleHeight);
        return state;
    }

    private static void EndScrollView(WheelGuard guard, bool hideEvent)
    {
        var current = Event.current;
        var typeBefore = current.type;
        if (hideEvent) current.type = EventType.Used;

        // Still unused here means no nested view took it, so this outermost view is about to.
        if (guard.Latch && current.type == EventType.ScrollWheel) WheelLatch.Touch();
        Widgets.EndScrollView();
        if (guard.Masked) current.type = guard.Restore;
        else if (hideEvent) current.type = typeBefore;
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