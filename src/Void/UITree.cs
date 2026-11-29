using RimWorld;
using UnityEngine;
using Verse;
using Void.Dev;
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

    /// <summary>
    ///     The scroll views and clips currently open while drawing, innermost last.
    /// </summary>
    private readonly List<Scope> _scopes = [];

    /// <summary>
    ///     The overlays still to draw, found while drawing what is below them: the node, and where it is in the window
    ///     compared to its layout (it may be in a scroll view, which it is drawn outside of).
    /// </summary>
    private readonly List<(int node, Vector2 shift, int depth)> _overlays = [];

    /// <summary>Scratch stack of <see cref="HitTest" />, one entry per open ancestor.</summary>
    private readonly List<HitScope> _hitStack = [];

    /// <summary>The nodes with something to do with the mouse that the mouse is over, topmost first, and where they are on screen. See <see cref="HitTest" />.</summary>
    private readonly List<int> _hits = [];
    private readonly List<Rect> _hitRects = [];

    /// <summary>The rects the nodes in <see cref="_hits" /> are drawn with: see <see cref="ClickEvent.Rect" />.</summary>
    private readonly List<Rect> _hitDrawRects = [];

    /// <summary>Scratch list of <see cref="HitTest" />: the same nodes before they are ordered and the hidden dropped.</summary>
    private readonly List<Candidate> _candidates = [];

    /// <summary>The nodes in <see cref="_hits" /> are the ones whose mark is the current stamp, so looking one up costs nothing.</summary>
    private int[] _hoverMark = new int[64];
    private int _hoverStamp;

    /// <summary>Scratch stack of <see cref="Resolve" />: where each open ancestor's subtree ends, and its text style.</summary>
    private readonly List<(int end, TextStyle text)> _textStack = [];

    /// <summary>The node a click began on, until the mouse is released: a click is a press and a release on the same node.</summary>
    private (ulong key, uint generation, MouseButton button)? _pressed;

    /// <summary>Made the first time the tree is painted with <see cref="VoidSettings.drawDebug" /> on.</summary>
    private DebugOverlay? _debugOverlay;

    /// <summary>The overlay that notes what is drawn: only during a paint with debug drawing on.</summary>
    internal DebugOverlay? Debugging { get; private set; }

    private static int _created;

    /// <summary>How many times the tree was built, so a rebuild within a frame is not mistaken for the same build.</summary>
    private int _buildCount;

    /// <summary>The frame (<see cref="Time.frameCount" />) the tree was last built in.</summary>
    private int _builtFrame = -1;

    private bool _disposed;

    /// <summary>Whether the last build threw.</summary>
    private bool _failed;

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

    /// <summary>A rect that holds everything, for where nothing cuts a node off.</summary>
    private static readonly Rect Everywhere = new(-100000f, -100000f, 200000f, 200000f);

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
            _failed = false;
        }
        catch (Exception e)
        {
            // A half-built frame has unclosed nodes, so a notice is drawn instead of it. Nothing is swept, so state is
            // still there when a later build gets through, and one is tried at the next event.
            Log.ErrorOnce($"[{VoidMod.ModName}] Building a UI tree failed: {e}", e.ToString().GetHashCode());
            Frame.Clear();
            _failed = true;
            return;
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
        var environment = Measurer.Environment();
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
                record.measure_hash = Nodes.Measure(record.key, resolved, environment);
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
        if (_failed && !_disposed && type == EventType.Repaint)
            using (new GUIColor(ColorLibrary.RedReadable))
            {
                Widgets.Label(rect, "This view failed to draw. The log has the error.");
            }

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
        _scopes.Clear();
        _overlays.Clear();

        // A blocker under the mouse hides the mouse from everything drawn before it, in two ways. Moving the mouse
        // away is what makes Mouse.IsOver false (hover), but GUI.Button and scroll views do not care where it is, so
        // clicks, drags and scrolling are also hidden by marking the event as used (see MouseMask).
        // A control that is already being dragged keeps its mouse, so it is not hidden then.
        var (occluder, occluderDepth) = HitTest(Event.current.mousePosition);
        if (GUIUtility.hotControl != 0) occluder = -1;

        // Controls also ignore an event that is already used, which does not depend on where they think the mouse is.
        // Painting needs the real type, so only the events that click, drag or scroll are changed.
        var type = Event.current.type;
        var pass = new DrawPass(type, CanHide(type), occluder, occluderDepth);

        Debugging = type == EventType.Repaint && VoidMod.Settings.drawDebug
            ? _debugOverlay ??= new DebugOverlay()
            : null;
        Debugging?.Begin();

        DrawRange(0, Frame.Count, Vector2.zero, 0, pass);

        // Overlays go on top of everything else, in the order they were found; one inside another is found while that
        // is drawn, so it ends up above it.
        for (var k = 0; k < _overlays.Count; k++)
        {
            var (node, shift, depth) = _overlays[k];
            DrawRange(node, (int)Frame.Records[node].subtree_end, shift, depth, pass);
        }

        // Back at the top: every scroll view is closed, so the mouse is where the nodes were hit tested. A vanilla
        // control drawn above has had its chance, and has used the event if it took it.
        DispatchClicks();

        Debugging?.Paint(this);
    }

    /// <summary>
    ///     Draws the nodes from <paramref name="start" /> up to <paramref name="end" />: the whole tree but its overlays,
    ///     or one overlay.
    /// </summary>
    /// <param name="shift">What to add to a node's layout to get the rect to draw it with, outside any scroll view.</param>
    /// <param name="depth">How many overlays these nodes are in.</param>
    private void DrawRange(int start, int end, Vector2 shift, int depth, DrawPass pass)
    {
        var mask = new MouseMask(pass.MaskType);

        // Closes the scroll views and clips even if a draw callback throws, so IMGUI's clip stack stays balanced.
        try
        {
            for (var i = start; i < end; i++)
            {
                // Unity works out the mouse again from its own when a clip is pushed or popped (a scroll view begins or
                // ends), which also throws away a hidden mouse. So the mask is lifted before the clip changes and put on
                // again for each node, from what the mouse is in the clip it is drawn in.
                mask.Lift();

                // Close the scroll views and clips whose content ended before this node.
                while (_scopes.Count > 0 && i >= _scopes[^1].End) CloseScope(pass.MaskType);

                var inner = _scopes.Count > 0 ? _scopes[^1] : default;
                var nodeShift = _scopes.Count > 0 ? inner.Shift : shift;
                var windowOffset = _scopes.Count > 0 ? inner.WindowOffset : shift;
                var layout = Frame.Layouts[i];
                var rect = new Rect(layout.x + nodeShift.x, layout.y + nodeShift.y, layout.width, layout.height);

                // An overlay waits until the rest is drawn.
                if (i != start && (Frame.Inputs[i].Flags & Interact.Overlay) != 0)
                {
                    _overlays.Add((i, windowOffset, depth + 1));
                    i = (int)Frame.Records[i].subtree_end - 1;
                    continue;
                }

                // Inside a scroll view or clip, skip nodes that are out of sight, along with their children.
                if (_scopes.Count > 0 && !inner.Visible.Overlaps(rect))
                {
                    i = (int)Frame.Records[i].subtree_end - 1;
                    continue;
                }

                // The overlay paints after everything, outside the scopes, so it is told where the node is out there.
                if (Debugging != null)
                {
                    var toWindow = windowOffset - nodeShift;
                    var seen = _scopes.Count > 0
                        ? new Rect(inner.Visible.position + toWindow, inner.Visible.size)
                        : Everywhere;
                    Debugging.Add(i, new Rect(rect.position + toWindow, rect.size), seen);
                }

                // Everything before the blocker is under it, including the nodes the blocker is inside of. The blocker
                // itself and what follows it are above everything blocked.
                var masked = pass.Occluder >= 0 &&
                             (depth < pass.OccluderDepth || (depth == pass.OccluderDepth && i < pass.Occluder));
                mask.Set(masked);

                var paints = pass.Type == EventType.Repaint;
                if (paints && Frame.Styles[i]?.backgroundColor is { } background)
                    Widgets.DrawBoxSolid(rect, background);
                Frame.Draws[i]?.Invoke(rect);
                if (paints) PaintContent(i, rect);
                if (Frame.Inputs[i].Flags != Interact.None && _hoverMark[i] == _hoverStamp &&
                    pass.Type == EventType.Repaint)
                    RunHover(i, rect);

                var subtreeEnd = (int)Frame.Records[i].subtree_end;
                var visible = _scopes.Count > 0 ? inner.Visible : Everywhere;
                if ((layout.flags & (NODE_SCROLL_X | NODE_SCROLL_Y)) != 0)
                {
                    mask.Lift();
                    var nested = InScrollView();
                    var state = BeginScrollView(Frame.Records[i].key, rect, layout, nested, masked && pass.MaskType,
                        out var guard);
                    // The children are in the content's coordinates, which start where the view is, less the scrolling.
                    var origin = rect.position - state.pos;
                    var seen = new Rect(visible.position - origin, visible.size);
                    _scopes.Add(new Scope(subtreeEnd, true, guard, masked, Intersect(state.VisibleRect, seen),
                        Vector2.zero, layout.x + windowOffset.x - state.pos.x, layout.y + windowOffset.y - state.pos.y));
                }
                else if ((layout.flags & (NODE_CLIP_X | NODE_CLIP_Y)) != 0 && subtreeEnd > i + 1)
                {
                    mask.Lift();
                    var clip = ClipRect(rect, layout.flags);
                    // Clipped without moving the coordinates: the children stay where they were laid out.
                    GUI.BeginClip(clip, -clip.position, Vector2.zero, false);
                    _scopes.Add(new Scope(subtreeEnd, false, default, masked, Intersect(visible, clip), nodeShift,
                        windowOffset.x, windowOffset.y));
                }
            }

            mask.Lift();
            while (_scopes.Count > 0) CloseScope(pass.MaskType);
        }
        finally
        {
            mask.Lift();
            while (_scopes.Count > 0) CloseScope(false);
        }
    }

    /// <summary>Paints what a node shows by itself, if anything: see <see cref="NodeContent" />.</summary>
    private void PaintContent(int index, Rect rect)
    {
        ref var content = ref Frame.Contents[index];
        switch (content.Value)
        {
            case string text:
                var look = Frame.Text[index];
                using (new GUIColor(look.Color))
                using (new TextBlock(look.Font, look.Anchor, look.Wrap))
                {
                    Widgets.Label(rect, look.Wrap ? text : text.Truncate(rect.width));
                }

                break;
            case Texture texture:
                using (new GUIColor(content.Tint))
                {
                    GUI.DrawTexture(rect, texture);
                }

                break;
        }
    }

    private bool InScrollView()
    {
        foreach (var scope in _scopes)
            if (scope.IsScrollView)
                return true;
        return false;
    }

    /// <summary>Closes the innermost scroll view or clip. The mouse is not hidden when this is called.</summary>
    private void CloseScope(bool maskType)
    {
        var scope = _scopes[^1];
        _scopes.RemoveAt(_scopes.Count - 1);
        if (scope.IsScrollView) EndScrollView(scope.Guard, scope.Masked && maskType);
        else GUI.EndClip();
    }

    /// <summary>A node's rect on the axes it clips, and as good as endless on the others.</summary>
    private static Rect ClipRect(Rect rect, uint flags)
    {
        if ((flags & NODE_CLIP_X) == 0) (rect.x, rect.width) = (Everywhere.x, Everywhere.width);
        if ((flags & NODE_CLIP_Y) == 0) (rect.y, rect.height) = (Everywhere.y, Everywhere.height);
        return rect;
    }

    /// <summary>
    ///     Hides the mouse from draw callbacks: moves it far away (hover) and marks mouse events as used (clicks, drags,
    ///     scrolling). It remembers what it replaced, and puts it back on <see cref="Lift" />. That is only right in the
    ///     clip that was current when it was set, so it has to be lifted before the clip changes.
    /// </summary>
    private struct MouseMask(bool maskType)
    {
        private bool _on;
        private bool _typeHidden;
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
            _typeHidden = maskType && CanHide(_type);
            current.mousePosition = new Vector2(-10000f, -10000f);
            if (_typeHidden) current.type = EventType.Used;
            _on = true;
        }

        public void Lift()
        {
            if (!_on) return;
            var current = Event.current;
            current.mousePosition = _position;
            if (_typeHidden) current.type = _type;
            _on = false;
        }
    }

    /// <summary>
    ///     Works out which nodes with something to do with the mouse the mouse is over, as they are on screen: scrolled
    ///     by the scroll views they are in, and cut off by those and by clips, none of which reach into an overlay. They
    ///     go into <see cref="_hits" /> topmost first (an overlay is above what is not, and otherwise a node drawn later
    ///     is above one drawn earlier), and the walk stops at the first node that is occluded: whatever is drawn before
    ///     one of those is not under the mouse.
    /// </summary>
    /// <returns>The index of that occluding node, or -1, and how many overlays it is in.</returns>
    private (int node, int depth) HitTest(Vector2 mouse)
    {
        _hits.Clear();
        _hitRects.Clear();
        _hitDrawRects.Clear();
        _hoverStamp++;
        var last = Frame.LastInteractive;
        if (last < 0) return (-1, 0);
        if (_hoverMark.Length < Frame.Count) Array.Resize(ref _hoverMark, Math.Max(Frame.Count, _hoverMark.Length * 2));

        // Children of a scroll view are laid out in its content space (see NodeOut): they sit at the view's position
        // minus how far it is scrolled, and only the part inside the view is on screen. Other nodes move nothing.
        var stack = _hitStack;
        stack.Clear();
        stack.Add(new HitScope(int.MaxValue, Vector2.zero, Vector2.zero, Everywhere, false, 0));

        _candidates.Clear();
        for (var i = 0; i <= last; i++)
        {
            while (stack[^1].End <= i) stack.RemoveAt(stack.Count - 1);
            var scope = stack[^1];
            var l = Frame.Layouts[i];
            var screen = new Rect(l.x + scope.Offset.x, l.y + scope.Offset.y, l.width, l.height);
            var flags = Frame.Inputs[i].Flags;

            if ((flags & Interact.Overlay) != 0 && i > 0)
                // Drawn outside every scroll view and clip it is in, at the place it has there.
                scope = scope with { Shift = scope.Offset, Clip = Everywhere, Depth = scope.Depth + 1 };
            // A node out of sight is not drawn, and neither is anything in it, overlays included.
            else if (!scope.Hidden && scope.Clip != Everywhere && !scope.Clip.Overlaps(screen))
                scope = scope with { Hidden = true };

            if (flags != Interact.None && i > 0 && !scope.Hidden && scope.Clip.Contains(mouse) && screen.Contains(mouse))
                _candidates.Add(new Candidate(i, scope.Depth, screen,
                    new Rect(l.x + scope.Shift.x, l.y + scope.Shift.y, l.width, l.height)));

            var end = (int)Frame.Records[i].subtree_end;
            if (end <= i + 1) continue;

            if ((l.flags & (NODE_SCROLL_X | NODE_SCROLL_Y)) != 0)
            {
                var pos = Nodes.Get<ScrollState>(Frame.Records[i].key, "scroll")?.pos ?? Vector2.zero;
                var view = new Rect(screen.x, screen.y, screen.width - l.scrollbar_width,
                    screen.height - l.scrollbar_height);
                scope = scope with
                {
                    Offset = new Vector2(screen.x - pos.x, screen.y - pos.y), Shift = Vector2.zero,
                    Clip = Intersect(scope.Clip, view)
                };
            }
            else if ((l.flags & (NODE_CLIP_X | NODE_CLIP_Y)) != 0)
            {
                scope = scope with { Clip = Intersect(scope.Clip, ClipRect(screen, l.flags)) };
            }

            stack.Add(scope with { End = end });
        }

        // Bottom first, the order they are drawn in.
        _candidates.Sort(static (a, b) => a.Depth != b.Depth ? a.Depth - b.Depth : a.Node - b.Node);

        for (var k = _candidates.Count - 1; k >= 0; k--)
        {
            var candidate = _candidates[k];
            _hits.Add(candidate.Node);
            _hitRects.Add(candidate.Screen);
            _hitDrawRects.Add(candidate.Draw);
            _hoverMark[candidate.Node] = _hoverStamp;
            if ((Frame.Inputs[candidate.Node].Flags & Interact.Occlude) != 0)
                return (candidate.Node, candidate.Depth);
        }

        return (-1, 0);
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


            var click = new ClickEvent(_hitDrawRects[k], _hitRects[k], button, modifiers, clickCount);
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
    private ScrollState BeginScrollView(ulong key, Rect rect, NodeOut layout, bool nested, bool hideEvent,
        out WheelGuard guard)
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
        hideEvent &= CanHide(typeBefore);
        if (hideEvent) current.type = EventType.Used;
        if (current.type == EventType.ScrollWheel && rect.Contains(current.mousePosition))
        {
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
        hideEvent &= CanHide(typeBefore);
        if (hideEvent) current.type = EventType.Used;

        // Still unused here means no nested view took it, so this outermost view is about to.
        if (guard.Latch && current.type == EventType.ScrollWheel) WheelLatch.Touch();
        Widgets.EndScrollView();
        if (guard.Masked) current.type = guard.Restore;
        else if (hideEvent) current.type = typeBefore;
    }

    /// <summary>
    ///     Whether an event of this type is hidden from a control by marking it as used: one that clicks, drags or
    ///     scrolls. Nothing else is touched. In particular not Ignore, which is what an event reads as inside a clip that
    ///     does not hold the mouse: writing that back would lose it for everything outside the clip.
    /// </summary>
    private static bool CanHide(EventType type)
    {
        return type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel;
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

    /// <summary>What every part of drawing one event shares.</summary>
    private readonly record struct DrawPass(EventType Type, bool MaskType, int Occluder, int OccluderDepth);

    /// <summary>An open scroll view or clip.</summary>
    /// <param name="End">The index of the first node that is no longer in it.</param>
    /// <param name="Visible">What of it can be seen, in its children's coordinates.</param>
    /// <param name="Shift">What to add to a child's layout to get the rect to draw it with.</param>
    private readonly record struct Scope(
        int End,
        bool IsScrollView,
        WheelGuard Guard,
        bool Masked,
        Rect Visible,
        Vector2 Shift,
        float WindowX,
        float WindowY)
    {
        /// <summary>What to add to a child's layout to get where it is in the window.</summary>
        public Vector2 WindowOffset => new(WindowX, WindowY);
    }

    /// <param name="Offset">What to add to a child's layout to get where it is in the window.</param>
    /// <param name="Shift">What to add to a child's layout to get the rect it is drawn with.</param>
    /// <param name="Clip">The part of the window its children can be seen in.</param>
    /// <param name="Hidden">Whether it is out of sight, so none of it is drawn.</param>
    /// <param name="Depth">How many overlays its children are in.</param>
    private readonly record struct HitScope(int End, Vector2 Offset, Vector2 Shift, Rect Clip, bool Hidden, int Depth);

    private readonly record struct Candidate(int Node, int Depth, Rect Screen, Rect Draw);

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