using UnityEngine;
using Verse;

namespace Void;

/// <summary>
///     A small modal window that appears next to the control that opened it. A click anywhere else only closes it: the
///     click is swallowed, as with a <see cref="FloatMenu" />. It also closes when its owner closes.
///     <para>
///         Subclass it, set <see cref="Window.InitialSize" /> and draw the contents in
///         <see cref="Void.DevWindow.DoWindowContents(Void.UIBranch)" />. Open it with <see cref="Open" />.
///     </para>
/// </summary>
public abstract class Popover : OwnedWindow
{
    private readonly Rect _anchor;
    private readonly Window? _popoverOwner;
    private readonly Rect _ownerRect;

    /// <param name="owner">The window this one belongs to; it closes along with it.</param>
    /// <param name="anchor">The control's rect as the button reported it, in local GUI space.</param>
    protected Popover(Window owner, Rect anchor) : base(owner)
    {
        _anchor = new Rect(UI.GUIToScreenPoint(anchor.position), anchor.size);
        _popoverOwner = owner;
        _ownerRect = owner?.windowRect ?? default;

        draggable = false;
        resizeable = false;
        layer = WindowLayer.Dialog;
    }

    protected sealed override string Title => "";

    protected sealed override bool ShowTitleBar => false;

    /// <summary>Opens the popover. One of the same type that is already open is replaced.</summary>
    public static void Open(Popover popover)
    {
        Find.WindowStack.Add(popover);
    }

    /// <summary>Which side of the anchor the popover sits on. Flips to the opposite side when there is no room.</summary>
    protected virtual PopoverSide Side => PopoverSide.Top;

    /// <summary>
    ///     How the popover lines up with the anchor along that side: <see cref="PopoverAlign.Start" /> shares the anchor's
    ///     left edge (top and bottom) or top edge (left and right).
    /// </summary>
    protected virtual PopoverAlign Align => PopoverAlign.Center;

    /// <summary>Space between the anchor and the popover.</summary>
    protected virtual float Offset => 4f;

    /// <summary>
    ///     The width is <see cref="Window.InitialSize" />'s; the height is whatever the content needs, once it has been
    ///     drawn. Until then, <see cref="Window.InitialSize" />'s height.
    /// </summary>
    protected sealed override bool FitToContent => true;

    // The window border drawn around the content, on both sides.
    private const float BorderThickness = 2f;

    /// <summary>
    ///     The anchor is where the control was when the popover opened, so scrolling anything else closes it. Read from the
    ///     raw input rather than from the GUI event: by the time the windows are asked, the event has been used up.
    /// </summary>
    public override void WindowUpdate()
    {
        base.WindowUpdate();

        if (Input.mouseScrollDelta == Vector2.zero) return;
        if (!windowRect.Contains(UI.MousePositionOnUIInverted)) Close();
    }

    /// <summary>
    ///     Follows the content's height. Placed again rather than just resized, so a popover above its anchor keeps its
    ///     bottom edge at the anchor instead of growing over it.
    /// </summary>
    public override void ExtraOnGUI()
    {
        base.ExtraOnGUI();

        // The shadow is drawn by the window stack, around windowRect, so it waits for the right size too.
        drawShadow = contentHeight > 0f;

        // The anchor is where the control was when the popover opened, so close if the owner moves.
        if (_popoverOwner != null && _popoverOwner.windowRect != _ownerRect)
        {
            Close();
            return;
        }

        var height = contentHeight + BorderThickness;
        if (contentHeight > 0f && !Mathf.Approximately(windowRect.height, height))
            Place(new Vector2(InitialSize.x, height));
    }

    /// <summary>
    ///     Until the content has been measured the window is still the wrong size: it is laid out as usual, but off screen
    ///     (a group's clip does not apply to <see cref="GUI.Window" />), and put back before anything else sees it.
    /// </summary>
    public override void WindowOnGUI()
    {
        if (contentHeight > 0f)
        {
            base.WindowOnGUI();
            return;
        }

        var placed = windowRect;
        windowRect = new Rect(-10000f, -10000f, placed.width, placed.height);
        try
        {
            base.WindowOnGUI();
        }
        finally
        {
            windowRect = placed;
        }
    }

    /// <summary>Placed on <see cref="Side" /> and <see cref="Align" /> of the anchor, and always fully on screen.</summary>
    public override void SetInitialSizeAndPosition()
    {
        Place(InitialSize);
    }

    private void Place(Vector2 size)
    {
        var rect = PlaceOn(Side, size);

        // Doesn't fit on that side: try the opposite one, and stay if that doesn't fit either.
        if (!FitsOnScreen(rect))
        {
            var flipped = PlaceOn(Opposite(Side), size);
            if (FitsOnScreen(flipped)) rect = flipped;
        }

        rect.x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, UI.screenWidth - size.x));
        rect.y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, UI.screenHeight - size.y));

        windowRect = rect.Rounded();
    }

    private Rect PlaceOn(PopoverSide side, Vector2 size)
    {
        var a = _anchor;
        var x = side switch
        {
            PopoverSide.Left => a.xMin - size.x - Offset,
            PopoverSide.Right => a.xMax + Offset,
            _ => Aligned(a.xMin, a.xMax, size.x)
        };
        var y = side switch
        {
            PopoverSide.Top => a.yMin - size.y - Offset,
            PopoverSide.Bottom => a.yMax + Offset,
            _ => Aligned(a.yMin, a.yMax, size.y)
        };

        return new Rect(x, y, size.x, size.y);
    }

    /// <summary>The start of a span of <paramref name="length" />, lined up with the anchor's edges from min to max.</summary>
    private float Aligned(float min, float max, float length)
    {
        return Align switch
        {
            PopoverAlign.Center => (min + max - length) / 2f,
            PopoverAlign.End => max - length,
            _ => min
        };
    }

    private static bool FitsOnScreen(Rect r)
    {
        return r.xMin >= 0f && r.yMin >= 0f && r.xMax <= UI.screenWidth && r.yMax <= UI.screenHeight;
    }

    private static PopoverSide Opposite(PopoverSide side)
    {
        return side switch
        {
            PopoverSide.Top => PopoverSide.Bottom,
            PopoverSide.Bottom => PopoverSide.Top,
            PopoverSide.Left => PopoverSide.Right,
            _ => PopoverSide.Left
        };
    }
}

/// <summary>Which side of its anchor a <see cref="Popover" /> sits on.</summary>
public enum PopoverSide
{
    Top,
    Bottom,
    Left,
    Right
}

/// <summary>How a <see cref="Popover" /> lines up with its anchor along the side it sits on.</summary>
public enum PopoverAlign
{
    Start,
    Center,
    End
}
