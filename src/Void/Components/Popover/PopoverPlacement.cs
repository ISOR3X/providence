using UnityEngine;

namespace Void;

/// <summary>Which side of its anchor a popover sits on.</summary>
public enum PopoverSide
{
    Bottom,
    Top,
    Right,
    Left
}

/// <summary>How a popover lines up with its anchor along the side it sits on.</summary>
public enum PopoverAlign
{
    /// <summary>The left edges line up (above and below), or the top edges (left and right).</summary>
    Start,
    Center,

    /// <summary>The right edges line up (above and below), or the bottom edges (left and right).</summary>
    End
}

/// <summary>Where a popover goes. Everything is in the coordinates of window rects.</summary>
internal static class PopoverPlacement
{
    /// <summary>Space between the anchor and the popover.</summary>
    public const float Offset = 4f;

    /// <summary>
    ///     The rect of a popover of <paramref name="size" />: on <paramref name="side" /> of the anchor, or on the
    ///     opposite side if it does not fit there and that one has more room, and always moved onto the screen.
    /// </summary>
    public static Rect Place(Rect anchor, Vector2 size, Vector2 screen, PopoverSide side, PopoverAlign align)
    {
        var needed = Vertical(side) ? size.y : size.x;
        var room = Room(anchor, screen, side);
        if (needed > room && Room(anchor, screen, Opposite(side)) > room) side = Opposite(side);

        var x = side switch
        {
            PopoverSide.Left => anchor.xMin - Offset - size.x,
            PopoverSide.Right => anchor.xMax + Offset,
            _ => Aligned(anchor.xMin, anchor.xMax, size.x, align)
        };
        var y = side switch
        {
            PopoverSide.Top => anchor.yMin - Offset - size.y,
            PopoverSide.Bottom => anchor.yMax + Offset,
            _ => Aligned(anchor.yMin, anchor.yMax, size.y, align)
        };

        x = Mathf.Clamp(x, 0f, Mathf.Max(0f, screen.x - size.x));
        y = Mathf.Clamp(y, 0f, Mathf.Max(0f, screen.y - size.y));
        return new Rect(Mathf.Round(x), Mathf.Round(y), size.x, size.y);
    }

    /// <summary>
    ///     The side of the anchor a placed popover ended up on, of <paramref name="asked" /> and its opposite.
    /// </summary>
    public static PopoverSide SideOf(Rect placed, Rect anchor, PopoverSide asked)
    {
        var other = Opposite(asked);
        var there = other switch
        {
            PopoverSide.Top => placed.yMax <= anchor.yMin,
            PopoverSide.Bottom => placed.yMin >= anchor.yMax,
            PopoverSide.Left => placed.xMax <= anchor.xMin,
            _ => placed.xMin >= anchor.xMax
        };
        return there ? other : asked;
    }

    /// <summary>
    ///     How tall a popover may be: above or below its anchor, the larger of the two rooms, so it never has to cover
    ///     the anchor; beside it, the screen.
    /// </summary>
    public static float MaxHeight(Rect anchor, Vector2 screen, PopoverSide side)
    {
        if (!Vertical(side)) return screen.y;
        return Mathf.Floor(Mathf.Max(0f,
            Mathf.Max(Room(anchor, screen, PopoverSide.Top), Room(anchor, screen, PopoverSide.Bottom))));
    }

    private static float Room(Rect anchor, Vector2 screen, PopoverSide side)
    {
        return side switch
        {
            PopoverSide.Top => anchor.yMin - Offset,
            PopoverSide.Bottom => screen.y - anchor.yMax - Offset,
            PopoverSide.Left => anchor.xMin - Offset,
            _ => screen.x - anchor.xMax - Offset
        };
    }

    private static bool Vertical(PopoverSide side)
    {
        return side is PopoverSide.Top or PopoverSide.Bottom;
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

    private static float Aligned(float min, float max, float length, PopoverAlign align)
    {
        return align switch
        {
            PopoverAlign.Center => (min + max - length) / 2f,
            PopoverAlign.End => max - length,
            _ => min
        };
    }
}
