using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Steam;

namespace Void;

public class ScrollState
{
    internal ScrollView.Axis Dragged;
    internal int ControlId;
    internal Vector2 StartMouse;
    internal Vector2 StartPos;

    public Rect VisibleRect;
    public Vector2 pos;
}

/// <summary>
///     The scroll view of a <see cref="UITree" />: a clip with scrolled coordinates, the mouse wheel, and a thin thumb
///     floating over the content, styled like the frame profiler's, so no room is kept for a scrollbar. It is Void's own because the game's scroll views
///     draw a wide bar whatever style they are given.
///     <para>
///         While the mouse is on a thumb, or drags one, it is hidden from the content (see <see cref="TakesMouse" />).
///         The thumb takes its clicks in <see cref="Begin" />, before the content can, and is painted in
///         <see cref="End" />, over it. The wheel is also handled in <see cref="End" />, so what is inside, nested views
///         included, gets it first. Which view a scroll gesture belongs to is up to <see cref="WheelLatch" />.
///     </para>
/// </summary>
internal static class ScrollView
{
    internal enum Axis
    {
        None,
        X,
        Y
    }

    /// <summary>How far one unit of wheel delta scrolls, as in the game's scroll views.</summary>
    internal const float WheelStep = 40f;

    private const float Thickness = 6f;

    /// <summary>Between a thumb and the edge it floats along.</summary>
    private const float EdgeMargin = 2f;

    private const float MinLength = 24f;

    /// <summary>How much further than the thumb itself, on the side of the content, it can be grabbed.</summary>
    private const float GrabSlack = 2f;

    /// <param name="Rect">The view, in the coordinates around it.</param>
    /// <param name="Max">How far it can be scrolled; zero on an axis that does not scroll.</param>
    /// <param name="Interactive">Whether the mouse can reach it, which it cannot under a blocker.</param>
    internal readonly record struct Opened(ScrollState State, Rect Rect, Vector2 Max, bool Interactive);

    /// <summary>
    ///     Opens the view: what is drawn until <see cref="End" /> is in the coordinates of the content, which start at
    ///     the view's corner less <see cref="ScrollState.pos" />.
    /// </summary>
    public static Opened Begin(Rect rect, ScrollState state, Vector2 content, bool scrollX, bool scrollY,
        bool interactive)
    {
        var max = Max(rect, content, scrollX, scrollY);
        var view = new Opened(state, rect, max, interactive);

        HandleThumbs(view);
        if (interactive) SteamDeck.HandleTouchScreenScrollViewScroll(rect, ref state.pos);
        state.pos = Clamp(state.pos, max);
        state.VisibleRect = new Rect(state.pos, rect.size);

        // What Mouse.IsOver goes by to leave out what is scrolled out of sight, as in the game's scroll views, and here
        // also what is under a thumb.
        var over = Widgets.mouseOverScrollViewStack;
        var mouse = Event.current.mousePosition;
        over.Push((over.Count == 0 || over.Peek()) && rect.Contains(mouse) && !TakesMouse(rect, max, state, mouse));
        GUI.BeginClip(rect, -state.pos, Vector2.zero, false);
        return view;
    }

    public static void End(Opened view)
    {
        GUI.EndClip();
        Widgets.mouseOverScrollViewStack.Pop();

        if (view.Interactive) HandleWheel(view);
        if (Event.current.type != EventType.Repaint) return;

        Paint(view, Axis.X);
        Paint(view, Axis.Y);
    }

    /// <summary>How far a view of content this size can be scrolled.</summary>
    internal static Vector2 Max(Rect view, Vector2 content, bool scrollX, bool scrollY)
    {
        return new Vector2(scrollX ? Mathf.Max(0f, content.x - view.width) : 0f,
            scrollY ? Mathf.Max(0f, content.y - view.height) : 0f);
    }

    /// <summary>
    ///     Whether the mouse belongs to a thumb, and so not to the content: it is on one, where a press would grab it, or
    ///     one is being dragged.
    /// </summary>
    internal static bool TakesMouse(Rect view, Vector2 max, ScrollState state, Vector2 mouse)
    {
        return state.Dragged != Axis.None || OverThumb(view, max, state.pos, Axis.Y, mouse) ||
               OverThumb(view, max, state.pos, Axis.X, mouse);
    }

    /// <summary>Where the thumb of an axis is, empty if the view cannot be scrolled along it.</summary>
    internal static Rect Thumb(Rect view, Vector2 max, Vector2 pos, Axis axis)
    {
        var vertical = axis == Axis.Y;
        var range = vertical ? max.y : max.x;
        if (range <= 0f) return default;

        var track = TrackLength(view, max, axis);
        var length = Length(view, max, axis);
        var offset = (track - length) * Mathf.Clamp01((vertical ? pos.y : pos.x) / range);
        return vertical
            ? new Rect(view.xMax - EdgeMargin - Thickness, view.y + offset, Thickness, length)
            : new Rect(view.x + offset, view.yMax - EdgeMargin - Thickness, length, Thickness);
    }

    /// <summary>
    ///     The scroll position after dragging a thumb by <paramref name="delta" /> from where it was at
    ///     <paramref name="start" />.
    /// </summary>
    internal static Vector2 Dragged(Rect view, Vector2 max, Vector2 start, Vector2 delta, Axis axis)
    {
        var room = TrackLength(view, max, axis) - Length(view, max, axis);
        if (room <= 0f) return start;

        if (axis == Axis.Y) start.y += delta.y * max.y / room;
        else start.x += delta.x * max.x / room;
        return Clamp(start, max);
    }

    /// <summary>How far along the view a thumb travels, its own length included.</summary>
    private static float TrackLength(Rect view, Vector2 max, Axis axis)
    {
        var length = axis == Axis.Y ? view.height : view.width;
        // With both thumbs, each stops short of the corner the other one runs into.
        var corner = max.x > 0f && max.y > 0f ? Thickness + EdgeMargin : 0f;
        return Mathf.Max(0f, length - corner);
    }

    /// <summary>The share of the track that the share of the content in view is, but long enough to grab.</summary>
    private static float Length(Rect view, Vector2 max, Axis axis)
    {
        var visible = axis == Axis.Y ? view.height : view.width;
        var content = visible + (axis == Axis.Y ? max.y : max.x);
        var track = TrackLength(view, max, axis);
        return Mathf.Clamp(track * visible / content, Mathf.Min(MinLength, track), track);
    }

    private static bool OverThumb(Rect view, Vector2 max, Vector2 pos, Axis axis, Vector2 mouse)
    {
        var thumb = Thumb(view, max, pos, axis);
        if (thumb.width <= 0f) return false;

        if (axis == Axis.Y) (thumb.xMin, thumb.xMax) = (thumb.xMin - GrabSlack, view.xMax);
        else (thumb.yMin, thumb.yMax) = (thumb.yMin - GrabSlack, view.yMax);
        return thumb.Contains(mouse);
    }

    private static void HandleThumbs(Opened view)
    {
        var state = view.State;
        var e = Event.current;
        // Asked for on every event, so the ids of the controls drawn after it do not shift.
        var controlId = GUIUtility.GetControlID(FocusType.Passive);

        if (state.Dragged != Axis.None)
        {
            // The mouse is asked for, as no events come in while it is outside the window, a release included.
            if (Input.GetMouseButton(0))
                state.pos = Dragged(view.Rect, view.Max, state.StartPos,
                    UI.MousePositionOnUIInverted - state.StartMouse, state.Dragged);
            else
                Release(state);
        }

        switch (e.GetTypeForControl(controlId))
        {
            case EventType.MouseDown when view.Interactive && e.button == 0:
                var axis = OverThumb(view.Rect, view.Max, state.pos, Axis.Y, e.mousePosition) ? Axis.Y
                    : OverThumb(view.Rect, view.Max, state.pos, Axis.X, e.mousePosition) ? Axis.X
                    : Axis.None;
                if (axis == Axis.None) return;

                GUIUtility.hotControl = state.ControlId = controlId;
                state.Dragged = axis;
                state.StartMouse = UI.MousePositionOnUIInverted;
                state.StartPos = state.pos;
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == controlId:
                e.Use();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == controlId:
                Release(state);
                e.Use();
                break;
        }
    }

    private static void Release(ScrollState state)
    {
        if (GUIUtility.hotControl == state.ControlId) GUIUtility.hotControl = 0;
        state.Dragged = Axis.None;
    }

    private static void HandleWheel(Opened view)
    {
        var e = Event.current;
        if (e.type != EventType.ScrollWheel || !view.Rect.Contains(e.mousePosition)) return;

        var state = view.State;
        var mouse = UI.MousePositionOnUIInverted;
        var owner = WheelLatch.Owner(e.delta, mouse);
        if (owner != null && owner != state) return;

        // A new gesture goes to the first view that can move; the ones inside are asked before the ones around them.
        var next = Clamp(state.pos + e.delta * WheelStep, view.Max);
        if (owner == null && next == state.pos) return;

        // The owner takes the wheel at its end too, so the view around it does not get it.
        WheelLatch.Claim(state, e.delta, mouse);
        state.pos = next;
        e.Use();
    }

    private static void Paint(Opened view, Axis axis)
    {
        var thumb = Thumb(view.Rect, view.Max, view.State.pos, axis);
        if (thumb.width <= 0f) return;

        var lit = view.State.Dragged == axis ||
                  (view.Interactive && GUIUtility.hotControl == 0 && Mouse.IsOver(thumb));
        ProfilerGui.Fill(thumb, lit ? ProfilerGui.ScrollThumbHover : ProfilerGui.ScrollThumb);
    }

    /// <summary>Keeps a scroll position within the content, in whole pixels so text stays sharp.</summary>
    private static Vector2 Clamp(Vector2 pos, Vector2 max)
    {
        return new Vector2(Mathf.Round(Mathf.Clamp(pos.x, 0f, max.x)), Mathf.Round(Mathf.Clamp(pos.y, 0f, max.y)));
    }
}
