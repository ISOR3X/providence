using UnityEngine;
using Verse;
using Verse.ProfilerUI;

namespace Void;

/// <summary>
///     A scroll view with the same contract as <see cref="Widgets.BeginScrollView(Rect, ref Vector2, Rect, bool)" /> and
///     <see cref="Widgets.EndScrollView" />, but with the slim scrollbar of the frame profiler instead of the built-in
///     one: a thin thumb without a track that lights up on hover and while dragged.
///     <code>
/// VoidScroll.Begin(outRect, ref pos, new Rect(0f, 0f, outRect.width - VoidScroll.Gutter, contentHeight));
/// // draw the content in coordinates that start at the top left of the content
/// VoidScroll.End();
/// </code>
///     <para>
///         <c>viewRect</c> is the size of the content, <c>outRect</c> the part of it that is visible. A scrollbar shows
///         along an axis when the content is larger than what is visible there, which takes <see cref="Gutter" /> from
///         the other axis, so leave that width free in <c>viewRect</c> like for the vanilla scrollbar.
///     </para>
///     <para>
///         This only adds the thumb. The offset and clipping, clamping and the mouse wheel are those of
///         <see cref="Widgets.BeginScrollView(Rect, ref Vector2, Rect, bool)" /> with its scrollbars off, so the wheel
///         behaves as it does there, including nesting: the innermost view under the mouse scrolls.
///     </para>
/// </summary>
public static class VoidScroll
{
    /// <summary>The thickness of the thumb.</summary>
    public const float BarThickness = 6f;

    /// <summary>
    ///     What a scroll view keeps free along the edge for its scrollbar: the thumb and a margin. Also the area where
    ///     a click grabs the thumb.
    /// </summary>
    public const float Gutter = BarThickness + GenUI.GapTiny;

    /// <summary>The distance between the thumb and the edge of the view.</summary>
    private const float BarInset = 2f;

    private const float MinThumbLength = 24f;

    private const int NoDrag = -1;

    private static readonly Stack<Frame> Frames = [];

    private static int _dragId = NoDrag;
    private static bool _dragVertical;

    /// <summary>Where on the thumb it was grabbed, so it does not jump to the mouse.</summary>
    private static float _grab;

    /// <summary>
    ///     Opens a scroll view. Everything drawn until <see cref="End" /> is in content coordinates and clipped to the
    ///     view. Dragging the thumb changes <paramref name="scrollPos" /> here, and it is kept within the content.
    /// </summary>
    /// <param name="id">
    ///     Tells the view apart from others while its thumb is dragged. Without it, one is taken from IMGUI, which
    ///     shifts when the number of controls drawn before it changes.
    /// </param>
    public static void Begin(Rect outRect, ref Vector2 scrollPos, Rect viewRect, int? id = null)
    {
        var key = id ?? GUIUtility.GetControlID(FocusType.Passive);

        // Each bar takes room from the other axis, so whether one shows depends on the other.
        var showX = viewRect.width > outRect.width;
        var showY = viewRect.height > outRect.height - (showX ? Gutter : 0f);
        showX = viewRect.width > outRect.width - (showY ? Gutter : 0f);
        var visibleW = outRect.width - (showY ? Gutter : 0f);
        var visibleH = outRect.height - (showX ? Gutter : 0f);

        var frame = new Frame(key, outRect, viewRect, showX, showY, visibleW, visibleH);
        scrollPos = HandleDrag(frame, scrollPos);

        // The built-in view limits scrolling to the content minus the rect it is given, so give it the visible part
        // when a bar takes room from that axis. With only a vertical bar the full width is kept, so the wheel also
        // works over the bar.
        var inner = outRect;
        if (showX) inner.height = visibleH;
        if (showX && showY) inner.width = visibleW;

        Widgets.BeginScrollView(inner, ref scrollPos, viewRect, false);
        Frames.Push(frame with { Pos = scrollPos });
    }

    /// <summary>
    ///     Closes the scroll view opened by the last <see cref="Begin" /> and draws its scrollbars on top.
    /// </summary>
    public static void End()
    {
        var f = Frames.Pop();
        Widgets.EndScrollView();

        if (Event.current.type != EventType.Repaint) return;

        var mouse = Event.current.mousePosition;
        if (f.ShowY) DrawThumb(f, true, mouse);
        if (f.ShowX) DrawThumb(f, false, mouse);
    }

    private static void DrawThumb(Frame f, bool vertical, Vector2 mouse)
    {
        var thumb = ThumbRect(f, vertical, f.Pos);
        var active = _dragId == f.Id && _dragVertical == vertical;
        ProfilerGui.Fill(thumb, active || thumb.Contains(mouse) ? ProfilerGui.ScrollThumbHover : ProfilerGui.ScrollThumb);
    }

    private static Vector2 HandleDrag(Frame f, Vector2 pos)
    {
        var e = Event.current;
        var mouse = e.mousePosition;

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (f.ShowY && f.HitZone(true).Contains(mouse)) Grab(f, true, pos, mouse);
            else if (f.ShowX && f.HitZone(false).Contains(mouse)) Grab(f, false, pos, mouse);
        }

        if (e.rawType == EventType.MouseUp && _dragId == f.Id) _dragId = NoDrag;
        if (_dragId != f.Id) return pos;

        // Mouse-up outside the window is never delivered, so look at the button as well.
        if (e.type == EventType.Repaint && !Input.GetMouseButton(0))
        {
            _dragId = NoDrag;
            return pos;
        }

        if (e.type is not (EventType.Repaint or EventType.MouseDrag)) return pos;

        var thumb = ThumbRect(f, _dragVertical, pos);
        if (_dragVertical)
        {
            var room = f.VisibleH - thumb.height;
            if (room > 0f) pos.y = Mathf.Clamp01((mouse.y - f.OutRect.y - _grab) / room) * f.MaxY;
        }
        else
        {
            var room = f.VisibleW - thumb.width;
            if (room > 0f) pos.x = Mathf.Clamp01((mouse.x - f.OutRect.x - _grab) / room) * f.MaxX;
        }

        return pos;
    }

    private static void Grab(Frame f, bool vertical, Vector2 pos, Vector2 mouse)
    {
        var thumb = ThumbRect(f, vertical, pos);
        _dragId = f.Id;
        _dragVertical = vertical;
        _grab = vertical
            ? thumb.Contains(mouse) ? mouse.y - thumb.y : thumb.height * 0.5f
            : thumb.Contains(mouse) ? mouse.x - thumb.x : thumb.width * 0.5f;
        Event.current.Use();
    }

    private static Rect ThumbRect(Frame f, bool vertical, Vector2 pos)
    {
        var visible = vertical ? f.VisibleH : f.VisibleW;
        var content = vertical ? f.ViewRect.height : f.ViewRect.width;
        var max = vertical ? f.MaxY : f.MaxX;
        var at = vertical ? pos.y : pos.x;

        var length = Mathf.Min(visible, Mathf.Max(MinThumbLength, visible * visible / content));
        var offset = max > 0f ? (visible - length) * Mathf.Clamp01(at / max) : 0f;
        return vertical
            ? new Rect(f.OutRect.xMax - BarThickness - BarInset, f.OutRect.y + offset, BarThickness, length)
            : new Rect(f.OutRect.x + offset, f.OutRect.yMax - BarThickness - BarInset, length, BarThickness);
    }

    private readonly record struct Frame(
        int Id, Rect OutRect, Rect ViewRect, bool ShowX, bool ShowY, float VisibleW, float VisibleH)
    {
        /// <summary>The scroll position the view was opened with, for drawing the thumb in <see cref="End" />.</summary>
        public Vector2 Pos { get; init; }

        public float MaxX => ShowX ? Mathf.Max(0f, ViewRect.width - VisibleW) : 0f;
        public float MaxY => ShowY ? Mathf.Max(0f, ViewRect.height - VisibleH) : 0f;

        public Rect HitZone(bool vertical)
        {
            return vertical
                ? new Rect(OutRect.xMax - Gutter, OutRect.y, Gutter, VisibleH)
                : new Rect(OutRect.x, OutRect.yMax - Gutter, VisibleW, Gutter);
        }
    }
}
