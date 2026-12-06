using UnityEngine;
using Verse;

namespace Void;

/// <summary>
///     Resizes a window by dragging its right edge, its bottom edge or the corner between them, in place of vanilla's
///     <see cref="WindowResizer" />: that draws a widget over the bottom right of the contents, while these edges are a
///     few pixels wide, shown under the mouse by a <see cref="ResizeCursor" /> and highlighted while dragged. The left
///     and top edges stay put, so the window's own coordinates hold for the whole drag.
///     <para>
///         <see cref="HandleInput" /> goes before the contents are drawn, so a grip wins the click from whatever is under
///         it, and <see cref="Paint" /> after, so the highlight is on top. <see cref="Follow" /> goes at the start of
///         <c>WindowOnGUI</c> and resizes the window. It asks for the mouse itself rather than waiting for drag events,
///         as the window gets none while the mouse is outside it, which is where it is when the window grows.
///     </para>
/// </summary>
internal sealed class WindowGrip
{
    private const float EdgeWidth = 5f;

    /// <summary>Larger than the edges, as the corner is the one that is aimed for.</summary>
    private const float CornerSize = 10f;

    private const float MinSize = 150f;

    private int _controlId;
    private Edges _dragged;
    private Vector2 _startMouse;
    private Vector2 _startSize;

    /// <summary>Starts and ends a drag, using the event if it was for the grip.</summary>
    public void HandleInput(Rect window)
    {
        var e = Event.current;
        // Asked for on every event, so the ids of the controls drawn after it do not shift.
        var controlId = GUIUtility.GetControlID(FocusType.Passive);

        switch (e.GetTypeForControl(controlId))
        {
            case EventType.MouseDown when e.button == 0:
                var edges = EdgesAt(e.mousePosition, window.size);
                if (edges == Edges.None || !Mouse.IsOver(window.AtZero())) return;

                // Holding the control keeps the contents from reacting to the mouse while it is dragged over them.
                GUIUtility.hotControl = _controlId = controlId;
                Begin(edges, UI.MousePositionOnUIInverted, window.size);
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == controlId:
                e.Use();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == controlId:
                End();
                e.Use();
                break;
        }
    }

    /// <summary>
    ///     Resizes the window to where the mouse has been dragged, and ends the drag once the button is up. Returns
    ///     whether <paramref name="resized" /> is a new rect for the window.
    /// </summary>
    public bool Follow(Rect window, out Rect resized)
    {
        resized = window;
        if (_dragged == Edges.None) return false;

        return Follow(window, UI.MousePositionOnUIInverted, Input.GetMouseButton(0),
            new Vector2(UI.screenWidth, UI.screenHeight), out resized);
    }

    /// <summary>Starts dragging <paramref name="edges" />, with the mouse at <paramref name="mouse" /> on the screen.</summary>
    internal void Begin(Edges edges, Vector2 mouse, Vector2 size)
    {
        _dragged = edges;
        _startMouse = mouse;
        _startSize = size;
    }

    internal bool Follow(Rect window, Vector2 mouse, bool held, Vector2 screen, out Rect resized)
    {
        resized = window;
        if (_dragged == Edges.None) return false;

        if (!held)
        {
            // The release may have been outside the window, which then got no event for it.
            End();
            return false;
        }

        // Measured from where the drag began rather than summing deltas, so clamping does not drift.
        resized = Resized(window, _startSize, mouse - _startMouse, _dragged, screen);
        return resized != window;
    }

    private void End()
    {
        if (_controlId != 0 && GUIUtility.hotControl == _controlId) GUIUtility.hotControl = 0;
        _controlId = 0;
        _dragged = Edges.None;
    }

    /// <summary>
    ///     Shows the cursor for the edge being dragged, or else the one under the mouse, and highlights a dragged one.
    /// </summary>
    public void Paint(Vector2 size)
    {
        if (Event.current.type != EventType.Repaint) return;

        var edges = _dragged != Edges.None ? _dragged : Hovered(size);
        if (edges != Edges.None) ResizeCursor.Show(CursorFor(edges));

        /*
        switch (_dragged)
        {
            case Edges.Right:
                Widgets.DrawHighlight(new Rect(size.x - EdgeWidth, 0f, EdgeWidth, size.y));
                break;
            case Edges.Bottom:
                Widgets.DrawHighlight(new Rect(0f, size.y - EdgeWidth, size.x, EdgeWidth));
                break;
            case Edges.Right | Edges.Bottom:
                Widgets.DrawHighlight(new Rect(size.x - CornerSize, size.y - CornerSize, CornerSize, CornerSize));
                break;
        }
        */
    }

    private static Edges Hovered(Vector2 size)
    {
        // A control that is being dragged across the edge is not about to resize the window.
        if (GUIUtility.hotControl != 0 || !Mouse.IsOver(new Rect(Vector2.zero, size))) return Edges.None;
        return EdgesAt(Event.current.mousePosition, size);
    }

    private static ResizeCursor.Shape CursorFor(Edges edges)
    {
        return edges switch
        {
            Edges.Right => ResizeCursor.Shape.Horizontal,
            Edges.Bottom => ResizeCursor.Shape.Vertical,
            _ => ResizeCursor.Shape.Diagonal
        };
    }

    /// <summary>Which edges a window of <paramref name="size" /> is grabbed by at <paramref name="mouse" />.</summary>
    internal static Edges EdgesAt(Vector2 mouse, Vector2 size)
    {
        if (!new Rect(Vector2.zero, size).Contains(mouse)) return Edges.None;
        if (mouse.x >= size.x - CornerSize && mouse.y >= size.y - CornerSize) return Edges.Right | Edges.Bottom;
        if (mouse.x >= size.x - EdgeWidth) return Edges.Right;
        return mouse.y >= size.y - EdgeWidth ? Edges.Bottom : Edges.None;
    }

    /// <summary>
    ///     <paramref name="window" /> after dragging <paramref name="edges" /> by <paramref name="delta" /> from when it
    ///     was <paramref name="startSize" />, in whole pixels. A dragged side stays at least the minimum size and, where
    ///     that allows, on the <paramref name="screen" />; the other one is left as it is.
    /// </summary>
    internal static Rect Resized(Rect window, Vector2 startSize, Vector2 delta, Edges edges, Vector2 screen)
    {
        if ((edges & Edges.Right) != 0)
            window.width = Side(startSize.x + delta.x, screen.x - window.x);
        if ((edges & Edges.Bottom) != 0)
            window.height = Side(startSize.y + delta.y, screen.y - window.y);
        return window;

        static float Side(float wanted, float room)
        {
            return Mathf.Round(Mathf.Max(MinSize, Mathf.Min(wanted, room)));
        }
    }

    [Flags]
    internal enum Edges
    {
        None = 0,
        Right = 1,
        Bottom = 2
    }
}