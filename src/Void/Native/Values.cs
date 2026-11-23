namespace Void.Native;

// Hand-written halves of the value types generated into NativeMethods.g.cs: constructors, equality and the
// Dimension/TrackSizingFunction helpers, matching the API of the Taffy.dll types they replace.

public partial struct TaffyDimension : IEquatable<TaffyDimension>
{
    public TaffyDimension(float value, TaffyUnit unit)
    {
        this.value = value;
        this.unit = (uint)unit;
    }

    public TaffyUnit Unit => (TaffyUnit)unit;

    public bool Equals(TaffyDimension other)
    {
        return value.Equals(other.value) && unit == other.unit;
    }

    public override bool Equals(object? obj)
    {
        return obj is TaffyDimension other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(value, unit);
    }

    public static bool operator ==(TaffyDimension a, TaffyDimension b)
    {
        return a.Equals(b);
    }

    public static bool operator !=(TaffyDimension a, TaffyDimension b)
    {
        return !a.Equals(b);
    }

    public static implicit operator TaffyDimension(float f)
    {
        return new TaffyDimension(f, TaffyUnit.Length);
    }
}

public partial struct TaffyTrackSizingFunction : IEquatable<TaffyTrackSizingFunction>
{
    public TaffyTrackSizingFunction(TaffyDimension min, TaffyDimension max)
    {
        this.min = min;
        this.max = max;
    }

    public bool Equals(TaffyTrackSizingFunction other)
    {
        return min == other.min && max == other.max && repeat == other.repeat;
    }

    public override bool Equals(object? obj)
    {
        return obj is TaffyTrackSizingFunction other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(min, max, repeat);
    }
}

public partial struct TaffyGridPlacement
{
    /// <param name="start">Grid line to start at, 0 = auto.</param>
    /// <param name="end">Grid line to end at, 0 = auto.</param>
    /// <param name="span">Number of tracks to span, only used when <paramref name="start" /> is 0.</param>
    public TaffyGridPlacement(short start = 0, short end = 0, ushort span = 0)
    {
        this.start = start;
        this.end = end;
        this.span = span;
    }
}

/// <summary>
///     A pair of values per axis, used for gaps: <see cref="Width" /> is the gap between columns, <see cref="Height" />
///     the gap between rows. A component with unit <see cref="TaffyUnit.None" /> keeps the default.
/// </summary>
public partial struct TaffyAxes
{
    public TaffyAxes(TaffyDimension width, TaffyDimension height)
    {
        Width = width;
        Height = height;
    }

    public TaffyAxes(TaffyDimension all) : this(all, all)
    {
    }

    /// <summary>The same length on both axes.</summary>
    public static implicit operator TaffyAxes(float all)
    {
        return new TaffyAxes(all);
    }
}

/// <summary>
///     A value per edge, used for padding and margin. An edge with unit <see cref="TaffyUnit.None" /> keeps the default.
/// </summary>
public partial struct TaffyEdges
{
    public TaffyEdges(TaffyDimension top, TaffyDimension right, TaffyDimension bottom, TaffyDimension left)
    {
        Top = top;
        Right = right;
        Bottom = bottom;
        Left = left;
    }

    public TaffyEdges(TaffyDimension all) : this(all, all, all, all)
    {
    }

    /// <summary>Like the two-value CSS shorthand: top and bottom, then left and right.</summary>
    public TaffyEdges(TaffyDimension vertical, TaffyDimension horizontal)
        : this(vertical, horizontal, vertical, horizontal)
    {
    }

    /// <summary>The same length on every edge.</summary>
    public static implicit operator TaffyEdges(float all)
    {
        return new TaffyEdges(all);
    }
}

public static class Dimension
{
    public static TaffyDimension Px(float value)
    {
        return new TaffyDimension(value, TaffyUnit.Length);
    }

    /// <param name="value">A fraction: 1 is 100%.</param>
    public static TaffyDimension Percent(float value)
    {
        return new TaffyDimension(value, TaffyUnit.Percent);
    }

    public static TaffyDimension Auto()
    {
        return new TaffyDimension(0f, TaffyUnit.Auto);
    }

    public static TaffyDimension MinContent()
    {
        return new TaffyDimension(0f, TaffyUnit.MinContent);
    }

    public static TaffyDimension MaxContent()
    {
        return new TaffyDimension(0f, TaffyUnit.MaxContent);
    }

    public static TaffyDimension Fr(float value = 1f)
    {
        return new TaffyDimension(value, TaffyUnit.Fr);
    }
}

public static class TrackSizingFunction
{
    public static TaffyTrackSizingFunction Px(float value)
    {
        return new TaffyTrackSizingFunction(Dimension.Px(value), Dimension.Px(value));
    }

    public static TaffyTrackSizingFunction Percent(float value)
    {
        return new TaffyTrackSizingFunction(Dimension.Percent(value), Dimension.Percent(value));
    }

    /// <summary>A flexible track, <c>minmax(auto, Nfr)</c> as in CSS.</summary>
    public static TaffyTrackSizingFunction Fr(float value = 1f)
    {
        return new TaffyTrackSizingFunction(Dimension.Auto(), Dimension.Fr(value));
    }

    public static TaffyTrackSizingFunction AutoTrack()
    {
        return new TaffyTrackSizingFunction(Dimension.Auto(), Dimension.Auto());
    }

    public static TaffyTrackSizingFunction MinContent()
    {
        return new TaffyTrackSizingFunction(Dimension.MinContent(), Dimension.MinContent());
    }

    public static TaffyTrackSizingFunction MaxContent()
    {
        return new TaffyTrackSizingFunction(Dimension.MaxContent(), Dimension.MaxContent());
    }

    public static TaffyTrackSizingFunction MinMax(TaffyDimension min, TaffyDimension max)
    {
        return new TaffyTrackSizingFunction(min, max);
    }

    /// <summary>
    ///     <c>repeat(auto-fill, minmax(minPx, 1fr))</c>: as many columns (or rows) of at least <paramref name="minPx" />
    ///     as fit, sharing the width between them. Empty tracks are kept, so a lone item does not stretch over the row.
    ///     Only for <c>GridCols</c> and <c>GridRows</c>, and the minimum must be a fixed length.
    /// </summary>
    public static TaffyTrackSizingFunction AutoFill(float minPx)
    {
        return AutoFill(Dimension.Px(minPx), Dimension.Fr());
    }

    /// <summary><c>repeat(auto-fill, minmax(min, max))</c>; see <see cref="AutoFill(float)" />.</summary>
    public static TaffyTrackSizingFunction AutoFill(TaffyDimension min, TaffyDimension max)
    {
        return new TaffyTrackSizingFunction(min, max) { repeat = 1 };
    }

    /// <summary>
    ///     <c>repeat(auto-fit, minmax(minPx, 1fr))</c>: like <see cref="AutoFill(float)" />, but tracks left without an
    ///     item collapse, so a few items stretch over the whole row.
    /// </summary>
    public static TaffyTrackSizingFunction AutoFit(float minPx)
    {
        return new TaffyTrackSizingFunction(Dimension.Px(minPx), Dimension.Fr()) { repeat = 2 };
    }
}
/// <summary>
///     Helpers for the partly set values of a <see cref="Style" />: a component with unit
///     <see cref="TaffyUnit.None" /> is unset and keeps the default, or the fallback when styles are merged.
/// </summary>
internal static class PartialValues
{
    private static bool IsSet(TaffyDimension d)
    {
        return d.Unit != TaffyUnit.None;
    }

    /// <summary>The dimension, or null when it is unset.</summary>
    public static TaffyDimension? OrNull(this TaffyDimension d)
    {
        return IsSet(d) ? d : null;
    }

    /// <summary>The value, or null when no component is set.</summary>
    public static TaffyAxes? OrNull(this TaffyAxes a)
    {
        return IsSet(a.Width) || IsSet(a.Height) ? a : null;
    }

    /// <summary>The value, or null when no edge is set.</summary>
    public static TaffyEdges? OrNull(this TaffyEdges e)
    {
        return IsSet(e.Top) || IsSet(e.Right) || IsSet(e.Bottom) || IsSet(e.Left) ? e : null;
    }

    /// <summary>Each component from <paramref name="top" /> when it is set, else from <paramref name="fallback" />.</summary>
    public static TaffyAxes? Overlay(this TaffyAxes? top, TaffyAxes? fallback)
    {
        if (top is not { } t) return fallback;
        if (fallback is not { } f) return t;
        return new TaffyAxes(IsSet(t.Width) ? t.Width : f.Width, IsSet(t.Height) ? t.Height : f.Height);
    }

    /// <summary>Each edge from <paramref name="top" /> when it is set, else from <paramref name="fallback" />.</summary>
    public static TaffyEdges? Overlay(this TaffyEdges? top, TaffyEdges? fallback)
    {
        if (top is not { } t) return fallback;
        if (fallback is not { } f) return t;
        return new TaffyEdges(
            IsSet(t.Top) ? t.Top : f.Top,
            IsSet(t.Right) ? t.Right : f.Right,
            IsSet(t.Bottom) ? t.Bottom : f.Bottom,
            IsSet(t.Left) ? t.Left : f.Left);
    }
}
