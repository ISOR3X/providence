using UnityEngine;
using Verse;
using Void.Native;

namespace Void;

/// <summary>Something the <see cref="StyleBuilder" /> methods work on: a style, or a node.</summary>
public interface IStyleable
{
    /// <summary>The style to change.</summary>
    Style EditStyle();
}

/// <summary>
///     Starting points for a fluent <see cref="Style" />, meant to be used with <c>using static Void.Styles;</c>:
///     <code>
///     root.Div(..., style: Row(GenUI.Gap).Flex1().MinHeight(0f));
///     </code>
///     Each call returns a <b>new</b> style, so one can be written inline where it is used. See
///     <see cref="StyleBuilder" /> for what can be chained on it.
/// </summary>
public static class Styles
{
    /// <summary>A flex container that lays its children out in a row.</summary>
    public static Style Row(TaffyAxes? gap = null)
    {
        return new Style { display = TaffyDisplay.Flex, flexDirection = TaffyFlexDirection.Row, gap = gap };
    }

    /// <summary>A flex container that lays its children out in a column.</summary>
    public static Style Column(TaffyAxes? gap = null)
    {
        return new Style { display = TaffyDisplay.Flex, flexDirection = TaffyFlexDirection.Column, gap = gap };
    }

    /// <summary>
    ///     A grid container. Give it columns with <see cref="StyleBuilder.GridCols" />; children fill the cells row by row.
    /// </summary>
    public static Style Grid(TaffyAxes? gap = null)
    {
        return new Style { display = TaffyDisplay.Grid, gap = gap };
    }

    /// <summary>An empty style, for a node that only needs a size, a margin or the like.</summary>
    public static Style Box()
    {
        return new Style();
    }
}

/// <summary>
///     Chainable setters for <see cref="Style" /> and for a <see cref="UINode" /> (see <see cref="UINode.EditStyle" />), named after Tailwind and GPUI (<c>flex-1</c>, <c>items-center</c>,
///     <c>justify-between</c>, <c>size-full</c>) wherever those have a name for the idiom. Spacing takes lengths, not a
///     scale: pass the <c>GenUI.Gap*</c> constants.
///     <para>
///         Every method changes the style it is called on and returns it, so start from <see cref="Styles" /> (or a new
///         <see cref="Style" />) and never chain on a style that is shared, such as a <c>static readonly</c> field.
///     </para>
///     <para>
///         Lengths are pixels unless given as a <see cref="TaffyDimension" />, e.g. <c>Dimension.Percent(0.5f)</c>.
///     </para>
/// </summary>
public static class StyleBuilder
{
    // Containers, as on <see cref="Styles" />: for a node, which is styled after it is built. An unset gap is left as it
    // was.
    public static T Row<T>(this T s, TaffyAxes? gap = null) where T : IStyleable
    {
        var style = s.EditStyle();
        style.display = TaffyDisplay.Flex;
        style.flexDirection = TaffyFlexDirection.Row;
        if (gap != null) style.gap = gap;
        return s;
    }

    public static T Column<T>(this T s, TaffyAxes? gap = null) where T : IStyleable
    {
        var style = s.EditStyle();
        style.display = TaffyDisplay.Flex;
        style.flexDirection = TaffyFlexDirection.Column;
        if (gap != null) style.gap = gap;
        return s;
    }

    public static T Grid<T>(this T s, TaffyAxes? gap = null) where T : IStyleable
    {
        var style = s.EditStyle();
        style.display = TaffyDisplay.Grid;
        if (gap != null) style.gap = gap;
        return s;
    }

    // Display.
    public static T Display<T>(this T s, TaffyDisplay display) where T : IStyleable
    {
        var style = s.EditStyle();
        style.display = display;
        return s;
    }

    /// <summary>Flex layout without choosing a direction, for a style that is merged over another one.</summary>
    public static T Flex<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.display = TaffyDisplay.Flex;
        return s;
    }

    /// <summary>Block layout: the children are stacked, and flex properties of the node do not apply to them.</summary>
    public static T Block<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.display = TaffyDisplay.Block;
        return s;
    }

    // Size.
    public static T Width<T>(this T s, TaffyDimension width) where T : IStyleable
    {
        var style = s.EditStyle();
        style.width = width;
        return s;
    }

    public static T Height<T>(this T s, TaffyDimension height) where T : IStyleable
    {
        var style = s.EditStyle();
        style.height = height;
        return s;
    }

    public static T Size<T>(this T s, TaffyDimension width, TaffyDimension height) where T : IStyleable
    {
        var style = s.EditStyle();
        style.width = width;
        style.height = height;
        return s;
    }

    public static T WidthFull<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.width = Dimension.Percent(1f);
        return s;
    }

    public static T HeightFull<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.height = Dimension.Percent(1f);
        return s;
    }

    public static T SizeFull<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.width = Dimension.Percent(1f);
        style.height = Dimension.Percent(1f);
        return s;
    }

    public static T MinWidth<T>(this T s, TaffyDimension width) where T : IStyleable
    {
        var style = s.EditStyle();
        style.minWidth = width;
        return s;
    }

    public static T MinHeight<T>(this T s, TaffyDimension height) where T : IStyleable
    {
        var style = s.EditStyle();
        style.minHeight = height;
        return s;
    }

    public static T MaxWidth<T>(this T s, TaffyDimension width) where T : IStyleable
    {
        var style = s.EditStyle();
        style.maxWidth = width;
        return s;
    }

    public static T MaxHeight<T>(this T s, TaffyDimension height) where T : IStyleable
    {
        var style = s.EditStyle();
        style.maxHeight = height;
        return s;
    }

    /// <summary>Minimum width and height, usually 0 so a flex child can shrink below its content.</summary>
    public static T MinSize<T>(this T s, TaffyDimension size) where T : IStyleable
    {
        var style = s.EditStyle();
        style.minWidth = size;
        style.minHeight = size;
        return s;
    }

    // Flex item.

    /// <summary>Takes the space that is left, and gives it up when there is not enough: grow 1, shrink 1, basis 0.</summary>
    public static T Flex1<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.flexGrow = 1f;
        style.flexShrink = 1f;
        style.flexBasis = 0f;
        return s;
    }

    /// <summary>Grows and shrinks from its own size: grow 1, shrink 1, basis auto.</summary>
    public static T FlexAuto<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.flexGrow = 1f;
        style.flexShrink = 1f;
        style.flexBasis = Dimension.Auto();
        return s;
    }

    /// <summary>Keeps its own size: grow 0, shrink 0.</summary>
    public static T FlexNone<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.flexGrow = 0f;
        style.flexShrink = 0f;
        return s;
    }

    public static T Grow<T>(this T s, float grow = 1f) where T : IStyleable
    {
        var style = s.EditStyle();
        style.flexGrow = grow;
        return s;
    }

    public static T Shrink<T>(this T s, float shrink = 1f) where T : IStyleable
    {
        var style = s.EditStyle();
        style.flexShrink = shrink;
        return s;
    }

    public static T FlexBasis<T>(this T s, TaffyDimension basis) where T : IStyleable
    {
        var style = s.EditStyle();
        style.flexBasis = basis;
        return s;
    }

    public static T FlexWrap<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.flexWrap = TaffyFlexWrap.Wrap;
        return s;
    }

    // Grid. Tracks come from <see cref="TrackSizingFunction" />: GridCols(Fr(1), Fr(2)), GridCols(AutoTrack(), Px(120f)).
    // The arrays are kept by the style, so do not change them afterwards.
    public static T GridCols<T>(this T s, params TaffyTrackSizingFunction[] columns) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gridTemplateColumns = columns;
        return s;
    }

    public static T GridRows<T>(this T s, params TaffyTrackSizingFunction[] rows) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gridTemplateRows = rows;
        return s;
    }

    // Grid placement of the node itself, named after Tailwind's col-span-N / col-span-full. The node is placed
    // automatically and takes up more than one cell.

    /// <summary>Spans <paramref name="span" /> columns, like CSS <c>grid-column: span N</c>.</summary>
    public static T ColSpan<T>(this T s, int span) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gridColumn = new TaffyGridPlacement(span: ToSpan(span));
        return s;
    }

    /// <summary>
    ///     Spans every column of the explicit grid, like Tailwind's <c>col-span-full</c> (<c>grid-column: 1 / -1</c>). The
    ///     parent needs <see cref="GridCols" />: columns that grid makes up by itself are not counted.
    /// </summary>
    public static T ColSpanFull<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gridColumn = new TaffyGridPlacement(1, -1);
        return s;
    }

    /// <summary>Spans <paramref name="span" /> rows, like CSS <c>grid-row: span N</c>.</summary>
    public static T RowSpan<T>(this T s, int span) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gridRow = new TaffyGridPlacement(span: ToSpan(span));
        return s;
    }

    /// <summary>
    ///     Spans every row of the explicit grid, like Tailwind's <c>row-span-full</c>. The parent needs
    ///     <see cref="GridRows" />.
    /// </summary>
    public static T RowSpanFull<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gridRow = new TaffyGridPlacement(1, -1);
        return s;
    }

    private static ushort ToSpan(int span)
    {
        if (span is < 1 or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(span), span, "A span is at least 1.");
        return (ushort)span;
    }

    // Alignment of the children inside their grid cells on the inline axis (the cross axis is ItemsStart and the like).
    public static T JustifyItems<T>(this T s, TaffyAlignItems align) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyItems = align;
        return s;
    }

    public static T JustifyItemsStart<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyItems = TaffyAlignItems.FlexStart;
        return s;
    }

    public static T JustifyItemsCenter<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyItems = TaffyAlignItems.Center;
        return s;
    }

    public static T JustifyItemsEnd<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyItems = TaffyAlignItems.FlexEnd;
        return s;
    }

    // Gap.
    public static T Gap<T>(this T s, TaffyAxes gap) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gap = gap;
        return s;
    }

    /// <summary>The gap between columns.</summary>
    public static T GapX<T>(this T s, TaffyDimension gap) where T : IStyleable
    {
        var style = s.EditStyle();
        var g = style.gap ?? default;
        g.Width = gap;
        style.gap = g;
        return s;
    }

    public static T GridFlow<T>(this T s, TaffyGridAutoFlow flow) where T : IStyleable
    {
        var style = s.EditStyle();
        style.gridAutoFlow = flow;
        return s;
    }

    /// <summary>The gap between rows.</summary>
    public static T GapY<T>(this T s, TaffyDimension gap) where T : IStyleable
    {
        var style = s.EditStyle();
        var g = style.gap ?? default;
        g.Height = gap;
        style.gap = g;
        return s;
    }

    // Padding and margin. An edge that was not set keeps the default.
    public static T Padding<T>(this T s, TaffyEdges padding) where T : IStyleable
    {
        var style = s.EditStyle();
        style.padding = padding;
        return s;
    }

    public static T PadX<T>(this T s, TaffyDimension p) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.padding ?? default;
        e.Left = p;
        e.Right = p;
        style.padding = e;
        return s;
    }

    public static T PadY<T>(this T s, TaffyDimension p) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.padding ?? default;
        e.Top = p;
        e.Bottom = p;
        style.padding = e;
        return s;
    }

    public static T PadTop<T>(this T s, TaffyDimension p) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.padding ?? default;
        e.Top = p;
        style.padding = e;
        return s;
    }

    public static T PadRight<T>(this T s, TaffyDimension p) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.padding ?? default;
        e.Right = p;
        style.padding = e;
        return s;
    }

    public static T PadBottom<T>(this T s, TaffyDimension p) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.padding ?? default;
        e.Bottom = p;
        style.padding = e;
        return s;
    }

    public static T PadLeft<T>(this T s, TaffyDimension p) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.padding ?? default;
        e.Left = p;
        style.padding = e;
        return s;
    }

    public static T Margin<T>(this T s, TaffyEdges margin) where T : IStyleable
    {
        var style = s.EditStyle();
        style.margin = margin;
        return s;
    }

    public static T MarginX<T>(this T s, TaffyDimension m) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.margin ?? default;
        e.Left = m;
        e.Right = m;
        style.margin = e;
        return s;
    }

    public static T MarginY<T>(this T s, TaffyDimension m) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.margin ?? default;
        e.Top = m;
        e.Bottom = m;
        style.margin = e;
        return s;
    }

    public static T MarginTop<T>(this T s, TaffyDimension m) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.margin ?? default;
        e.Top = m;
        style.margin = e;
        return s;
    }

    public static T MarginRight<T>(this T s, TaffyDimension m) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.margin ?? default;
        e.Right = m;
        style.margin = e;
        return s;
    }

    public static T MarginBottom<T>(this T s, TaffyDimension m) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.margin ?? default;
        e.Bottom = m;
        style.margin = e;
        return s;
    }

    public static T MarginLeft<T>(this T s, TaffyDimension m) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.margin ?? default;
        e.Left = m;
        style.margin = e;
        return s;
    }

    // Absolute positioning. The node leaves its parent's flow and is placed against the parent's padding box, so it
    // can overlay the parent's other children. Keep it outside scroll containers, or it scrolls with them.

    /// <summary>Takes the node out of its parent's flow; place it with <see cref="Inset" /> and friends.</summary>
    public static T Absolute<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.position = TaffyPosition.Absolute;
        return s;
    }

    public static T Relative<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.position = TaffyPosition.Relative;
        return s;
    }

    /// <summary>Like Tailwind's <c>inset-0</c>: pins all four edges, so an absolute node fills its parent.</summary>
    public static T Inset<T>(this T s, TaffyDimension all) where T : IStyleable
    {
        var style = s.EditStyle();
        style.inset = new TaffyEdges(all);
        return s;
    }

    public static T Inset<T>(this T s, TaffyEdges inset) where T : IStyleable
    {
        var style = s.EditStyle();
        style.inset = inset;
        return s;
    }

    public static T InsetTop<T>(this T s, TaffyDimension d) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.inset ?? default;
        e.Top = d;
        style.inset = e;
        return s;
    }

    public static T InsetRight<T>(this T s, TaffyDimension d) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.inset ?? default;
        e.Right = d;
        style.inset = e;
        return s;
    }

    public static T InsetBottom<T>(this T s, TaffyDimension d) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.inset ?? default;
        e.Bottom = d;
        style.inset = e;
        return s;
    }

    public static T InsetLeft<T>(this T s, TaffyDimension d) where T : IStyleable
    {
        var style = s.EditStyle();
        var e = style.inset ?? default;
        e.Left = d;
        style.inset = e;
        return s;
    }

    // Alignment of the children on the cross axis.
    public static T AlignItems<T>(this T s, TaffyAlignItems align) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignItems = align;
        return s;
    }

    public static T ItemsStart<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignItems = TaffyAlignItems.FlexStart;
        return s;
    }

    public static T ItemsCenter<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignItems = TaffyAlignItems.Center;
        return s;
    }

    public static T ItemsEnd<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignItems = TaffyAlignItems.FlexEnd;
        return s;
    }

    public static T ItemsStretch<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignItems = TaffyAlignItems.Stretch;
        return s;
    }

    public static T ItemsBaseline<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignItems = TaffyAlignItems.Baseline;
        return s;
    }

    // Alignment of the node itself on its parent's cross axis.
    public static T AlignSelf<T>(this T s, TaffyAlignItems align) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignSelf = align;
        return s;
    }

    public static T SelfStart<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignSelf = TaffyAlignItems.FlexStart;
        return s;
    }

    public static T SelfCenter<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignSelf = TaffyAlignItems.Center;
        return s;
    }

    public static T SelfEnd<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignSelf = TaffyAlignItems.FlexEnd;
        return s;
    }

    public static T SelfStretch<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignSelf = TaffyAlignItems.Stretch;
        return s;
    }

    // Distribution of the children on the main axis.
    public static T JustifyContent<T>(this T s, TaffyAlignContent justify) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = justify;
        return s;
    }

    public static T JustifyStart<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = TaffyAlignContent.FlexStart;
        return s;
    }

    public static T JustifyCenter<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = TaffyAlignContent.Center;
        return s;
    }

    public static T JustifyEnd<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = TaffyAlignContent.FlexEnd;
        return s;
    }

    public static T JustifyBetween<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = TaffyAlignContent.SpaceBetween;
        return s;
    }

    public static T JustifyAround<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = TaffyAlignContent.SpaceAround;
        return s;
    }

    public static T JustifyEvenly<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = TaffyAlignContent.SpaceEvenly;
        return s;
    }
    
    public static T JustifyStretch<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.justifyContent = TaffyAlignContent.Stretch;
        return s;
    }

    public static T AlignContent<T>(this T s, TaffyAlignContent align) where T : IStyleable
    {
        var style = s.EditStyle();
        style.alignContent = align;
        return s;
    }

    // Overflow.
    public static T OverflowX<T>(this T s, TaffyOverflow overflow) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowX = overflow;
        return s;
    }

    public static T OverflowY<T>(this T s, TaffyOverflow overflow) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowY = overflow;
        return s;
    }

    public static T OverflowHidden<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowX = TaffyOverflow.Hidden;
        style.overflowY = TaffyOverflow.Hidden;
        return s;
    }

    public static T OverflowScroll<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowX = TaffyOverflow.Scroll;
        style.overflowY = TaffyOverflow.Scroll;
        return s;
    }

    public static T OverflowXHidden<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowX = TaffyOverflow.Hidden;
        return s;
    }

    public static T OverflowYHidden<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowY = TaffyOverflow.Hidden;
        return s;
    }

    public static T OverflowXScroll<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowX = TaffyOverflow.Scroll;
        return s;
    }

    public static T OverflowYScroll<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowY = TaffyOverflow.Scroll;
        return s;
    }

    // Auto: scrolls, and reserves room for the scrollbar, only while the content does not fit (CSS `overflow: auto`).
    // Scroll always reserves it, even when there is nothing to scroll. Prefer Auto unless something has to line up
    // with the gutter, like a table header over its rows.

    public static T OverflowAuto<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowX = TaffyOverflow.Auto;
        style.overflowY = TaffyOverflow.Auto;
        return s;
    }

    public static T OverflowXAuto<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowX = TaffyOverflow.Auto;
        return s;
    }

    public static T OverflowYAuto<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.overflowY = TaffyOverflow.Auto;
        return s;
    }

    // Text and colors, which the components read.
    public static T TextColor<T>(this T s, Color? color) where T : IStyleable
    {
        var style = s.EditStyle();
        style.color = color;
        return s;
    }

    public static T Background<T>(this T s, Color color) where T : IStyleable
    {
        var style = s.EditStyle();
        style.backgroundColor = color;
        return s;
    }

    public static T Font<T>(this T s, GameFont font) where T : IStyleable
    {
        var style = s.EditStyle();
        style.fontSize = font;
        return s;
    }

    public static T Anchor<T>(this T s, TextAnchor anchor) where T : IStyleable
    {
        var style = s.EditStyle();
        style.textAnchor = anchor;
        return s;
    }

    public static T NoWrap<T>(this T s) where T : IStyleable
    {
        var style = s.EditStyle();
        style.wordWrap = false;
        return s;
    }

    /// <summary>Applies <paramref name="apply" /> when <paramref name="condition" /> holds.</summary>
    public static T When<T>(this T s, bool condition, Func<T, T> apply) where T : IStyleable
    {
        return condition ? apply(s) : s;
    }
}