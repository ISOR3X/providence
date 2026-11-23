using UnityEngine;
using Verse;
using Void.Native;

namespace Void;

/// <summary>
///     Starting points for a fluent <see cref="Style" />, meant to be used with <c>using static Void.Styles;</c>:
///     <code>
///     root.Div(..., style: Row().Gap(4).Flex1().MinHeight(0f));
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
///     Chainable setters for <see cref="Style" />, named after Tailwind and GPUI (<c>flex-1</c>, <c>items-center</c>,
///     <c>justify-between</c>, <c>size-full</c>) wherever those have a name for the idiom. Spacing takes lengths in pixels, or whole
///     steps of the 4px scale for the short names (<c>Gap(1)</c>, <c>Px(2)</c>, <c>W(44)</c>).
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
    // Display.
    public static Style Display(this Style s, TaffyDisplay display)
    {
        s.display = display;
        return s;
    }

    /// <summary>Flex layout without choosing a direction, for a style that is merged over another one.</summary>
    public static Style Flex(this Style s)
    {
        s.display = TaffyDisplay.Flex;
        return s;
    }

    /// <summary>Block layout: the children are stacked, and flex properties of the node do not apply to them.</summary>
    public static Style Block(this Style s)
    {
        s.display = TaffyDisplay.Block;
        return s;
    }

    // Size.
    public static Style Width(this Style s, TaffyDimension width)
    {
        s.width = width;
        return s;
    }

    public static Style Height(this Style s, TaffyDimension height)
    {
        s.height = height;
        return s;
    }

    public static Style Size(this Style s, TaffyDimension width, TaffyDimension height)
    {
        s.width = width;
        s.height = height;
        return s;
    }

    public static Style WFull(this Style s)
    {
        s.width = Dimension.Percent(1f);
        return s;
    }

    public static Style HFull(this Style s)
    {
        s.height = Dimension.Percent(1f);
        return s;
    }

    public static Style SizeFull(this Style s)
    {
        s.width = Dimension.Percent(1f);
        s.height = Dimension.Percent(1f);
        return s;
    }

    public static Style MinWidth(this Style s, TaffyDimension width)
    {
        s.minWidth = width;
        return s;
    }

    public static Style MinHeight(this Style s, TaffyDimension height)
    {
        s.minHeight = height;
        return s;
    }

    public static Style MaxWidth(this Style s, TaffyDimension width)
    {
        s.maxWidth = width;
        return s;
    }

    public static Style MaxHeight(this Style s, TaffyDimension height)
    {
        s.maxHeight = height;
        return s;
    }

    /// <summary>Minimum width and height, usually 0 so a flex child can shrink below its content.</summary>
    public static Style MinSize(this Style s, TaffyDimension size)
    {
        s.minWidth = size;
        s.minHeight = size;
        return s;
    }

    // Flex item.

    /// <summary>Takes the space that is left, and gives it up when there is not enough: grow 1, shrink 1, basis 0.</summary>
    public static Style Flex1(this Style s)
    {
        s.flexGrow = 1f;
        s.flexShrink = 1f;
        s.flexBasis = 0f;
        return s;
    }

    /// <summary>Grows and shrinks from its own size: grow 1, shrink 1, basis auto.</summary>
    public static Style FlexAuto(this Style s)
    {
        s.flexGrow = 1f;
        s.flexShrink = 1f;
        s.flexBasis = Dimension.Auto();
        return s;
    }

    /// <summary>Keeps its own size: grow 0, shrink 0.</summary>
    public static Style FlexNone(this Style s)
    {
        s.flexGrow = 0f;
        s.flexShrink = 0f;
        return s;
    }

    public static Style Grow(this Style s, float grow = 1f)
    {
        s.flexGrow = grow;
        return s;
    }

    public static Style Shrink(this Style s, float shrink = 1f)
    {
        s.flexShrink = shrink;
        return s;
    }

    public static Style FlexBasis(this Style s, TaffyDimension basis)
    {
        s.flexBasis = basis;
        return s;
    }

    public static Style FlexWrap(this Style s)
    {
        s.flexWrap = TaffyFlexWrap.Wrap;
        return s;
    }

    // Grid. Tracks come from <see cref="TrackSizingFunction" />: GridCols(Fr(1), Fr(2)), GridCols(AutoTrack(), Px(120f)).
    // The arrays are kept by the style, so do not change them afterwards.
    public static Style GridCols(this Style s, params TaffyTrackSizingFunction[] columns)
    {
        s.gridTemplateColumns = columns;
        return s;
    }

    public static Style GridRows(this Style s, params TaffyTrackSizingFunction[] rows)
    {
        s.gridTemplateRows = rows;
        return s;
    }

    // Grid placement of the node itself, named after Tailwind's col-span-N / col-span-full. The node is placed
    // automatically and takes up more than one cell.

    /// <summary>Spans <paramref name="span" /> columns, like CSS <c>grid-column: span N</c>.</summary>
    public static Style ColSpan(this Style s, int span)
    {
        s.gridColumn = new TaffyGridPlacement(span: ToSpan(span));
        return s;
    }

    /// <summary>
    ///     Spans every column of the explicit grid, like Tailwind's <c>col-span-full</c> (<c>grid-column: 1 / -1</c>). The
    ///     parent needs <see cref="GridCols" />: columns that grid makes up by itself are not counted.
    /// </summary>
    public static Style ColSpanFull(this Style s)
    {
        s.gridColumn = new TaffyGridPlacement(1, -1);
        return s;
    }

    /// <summary>Spans <paramref name="span" /> rows, like CSS <c>grid-row: span N</c>.</summary>
    public static Style RowSpan(this Style s, int span)
    {
        s.gridRow = new TaffyGridPlacement(span: ToSpan(span));
        return s;
    }

    /// <summary>
    ///     Spans every row of the explicit grid, like Tailwind's <c>row-span-full</c>. The parent needs
    ///     <see cref="GridRows" />.
    /// </summary>
    public static Style RowSpanFull(this Style s)
    {
        s.gridRow = new TaffyGridPlacement(1, -1);
        return s;
    }

    private static ushort ToSpan(int span)
    {
        if (span is < 1 or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(span), span, "A span is at least 1.");
        return (ushort)span;
    }

    // Alignment of the children inside their grid cells on the inline axis (the cross axis is ItemsStart and the like).
    public static Style JustifyItems(this Style s, TaffyAlignItems align)
    {
        s.justifyItems = align;
        return s;
    }

    public static Style JustifyItemsStart(this Style s)
    {
        s.justifyItems = TaffyAlignItems.FlexStart;
        return s;
    }

    public static Style JustifyItemsCenter(this Style s)
    {
        s.justifyItems = TaffyAlignItems.Center;
        return s;
    }

    public static Style JustifyItemsEnd(this Style s)
    {
        s.justifyItems = TaffyAlignItems.FlexEnd;
        return s;
    }

    // Gap.
    public static Style Gap(this Style s, TaffyAxes gap)
    {
        s.gap = gap;
        return s;
    }

    /// <summary>The gap between columns.</summary>
    public static Style GapX(this Style s, TaffyDimension gap)
    {
        var g = s.gap ?? default;
        g.Width = gap;
        s.gap = g;
        return s;
    }

    public static Style GridFlow(this Style s, TaffyGridAutoFlow flow)
    {
        s.gridAutoFlow = flow;
        return s;
    }

    /// <summary>The gap between rows.</summary>
    public static Style GapY(this Style s, TaffyDimension gap)
    {
        var g = s.gap ?? default;
        g.Height = gap;
        s.gap = g;
        return s;
    }

    // Padding and margin. An edge that was not set keeps the default.
    public static Style Padding(this Style s, TaffyEdges padding)
    {
        s.padding = padding;
        return s;
    }

    public static Style PadX(this Style s, TaffyDimension p)
    {
        var e = s.padding ?? default;
        e.Left = p;
        e.Right = p;
        s.padding = e;
        return s;
    }

    public static Style PadY(this Style s, TaffyDimension p)
    {
        var e = s.padding ?? default;
        e.Top = p;
        e.Bottom = p;
        s.padding = e;
        return s;
    }

    public static Style PadTop(this Style s, TaffyDimension p)
    {
        var e = s.padding ?? default;
        e.Top = p;
        s.padding = e;
        return s;
    }

    public static Style PadRight(this Style s, TaffyDimension p)
    {
        var e = s.padding ?? default;
        e.Right = p;
        s.padding = e;
        return s;
    }

    public static Style PadBottom(this Style s, TaffyDimension p)
    {
        var e = s.padding ?? default;
        e.Bottom = p;
        s.padding = e;
        return s;
    }

    public static Style PadLeft(this Style s, TaffyDimension p)
    {
        var e = s.padding ?? default;
        e.Left = p;
        s.padding = e;
        return s;
    }

    public static Style Margin(this Style s, TaffyEdges margin)
    {
        s.margin = margin;
        return s;
    }

    public static Style MarginX(this Style s, TaffyDimension m)
    {
        var e = s.margin ?? default;
        e.Left = m;
        e.Right = m;
        s.margin = e;
        return s;
    }

    public static Style MarginY(this Style s, TaffyDimension m)
    {
        var e = s.margin ?? default;
        e.Top = m;
        e.Bottom = m;
        s.margin = e;
        return s;
    }

    public static Style MarginTop(this Style s, TaffyDimension m)
    {
        var e = s.margin ?? default;
        e.Top = m;
        s.margin = e;
        return s;
    }

    public static Style MarginRight(this Style s, TaffyDimension m)
    {
        var e = s.margin ?? default;
        e.Right = m;
        s.margin = e;
        return s;
    }

    public static Style MarginBottom(this Style s, TaffyDimension m)
    {
        var e = s.margin ?? default;
        e.Bottom = m;
        s.margin = e;
        return s;
    }

    public static Style MarginLeft(this Style s, TaffyDimension m)
    {
        var e = s.margin ?? default;
        e.Left = m;
        s.margin = e;
        return s;
    }

    // Absolute positioning. The node leaves its parent's flow and is placed against the parent's padding box, so it
    // can overlay the parent's other children. Keep it outside scroll containers, or it scrolls with them.

    /// <summary>Takes the node out of its parent's flow; place it with <see cref="Inset" /> and friends.</summary>
    public static Style Absolute(this Style s)
    {
        s.position = TaffyPosition.Absolute;
        return s;
    }

    public static Style Relative(this Style s)
    {
        s.position = TaffyPosition.Relative;
        return s;
    }

    /// <summary>Like Tailwind's <c>inset-0</c>: pins all four edges, so an absolute node fills its parent.</summary>
    public static Style Inset(this Style s, TaffyDimension all)
    {
        s.inset = new TaffyEdges(all);
        return s;
    }

    public static Style Inset(this Style s, TaffyEdges inset)
    {
        s.inset = inset;
        return s;
    }

    public static Style InsetTop(this Style s, TaffyDimension d)
    {
        var e = s.inset ?? default;
        e.Top = d;
        s.inset = e;
        return s;
    }

    public static Style InsetRight(this Style s, TaffyDimension d)
    {
        var e = s.inset ?? default;
        e.Right = d;
        s.inset = e;
        return s;
    }

    public static Style InsetBottom(this Style s, TaffyDimension d)
    {
        var e = s.inset ?? default;
        e.Bottom = d;
        s.inset = e;
        return s;
    }

    public static Style InsetLeft(this Style s, TaffyDimension d)
    {
        var e = s.inset ?? default;
        e.Left = d;
        s.inset = e;
        return s;
    }

    // Alignment of the children on the cross axis.
    public static Style AlignItems(this Style s, TaffyAlignItems align)
    {
        s.alignItems = align;
        return s;
    }

    public static Style ItemsStart(this Style s)
    {
        s.alignItems = TaffyAlignItems.FlexStart;
        return s;
    }

    public static Style ItemsCenter(this Style s)
    {
        s.alignItems = TaffyAlignItems.Center;
        return s;
    }

    public static Style ItemsEnd(this Style s)
    {
        s.alignItems = TaffyAlignItems.FlexEnd;
        return s;
    }

    public static Style ItemsStretch(this Style s)
    {
        s.alignItems = TaffyAlignItems.Stretch;
        return s;
    }

    public static Style ItemsBaseline(this Style s)
    {
        s.alignItems = TaffyAlignItems.Baseline;
        return s;
    }

    // Alignment of the node itself on its parent's cross axis.
    public static Style AlignSelf(this Style s, TaffyAlignItems align)
    {
        s.alignSelf = align;
        return s;
    }

    public static Style SelfStart(this Style s)
    {
        s.alignSelf = TaffyAlignItems.FlexStart;
        return s;
    }

    public static Style SelfCenter(this Style s)
    {
        s.alignSelf = TaffyAlignItems.Center;
        return s;
    }

    public static Style SelfEnd(this Style s)
    {
        s.alignSelf = TaffyAlignItems.FlexEnd;
        return s;
    }

    public static Style SelfStretch(this Style s)
    {
        s.alignSelf = TaffyAlignItems.Stretch;
        return s;
    }

    // Distribution of the children on the main axis.
    public static Style JustifyContent(this Style s, TaffyAlignContent justify)
    {
        s.justifyContent = justify;
        return s;
    }

    public static Style JustifyStart(this Style s)
    {
        s.justifyContent = TaffyAlignContent.FlexStart;
        return s;
    }

    public static Style JustifyCenter(this Style s)
    {
        s.justifyContent = TaffyAlignContent.Center;
        return s;
    }

    public static Style JustifyEnd(this Style s)
    {
        s.justifyContent = TaffyAlignContent.FlexEnd;
        return s;
    }

    public static Style JustifyBetween(this Style s)
    {
        s.justifyContent = TaffyAlignContent.SpaceBetween;
        return s;
    }

    public static Style JustifyAround(this Style s)
    {
        s.justifyContent = TaffyAlignContent.SpaceAround;
        return s;
    }

    public static Style JustifyEvenly(this Style s)
    {
        s.justifyContent = TaffyAlignContent.SpaceEvenly;
        return s;
    }
    
    public static Style JustifyStretch(this Style s)
    {
        s.justifyContent = TaffyAlignContent.Stretch;
        return s;
    }

    public static Style AlignContent(this Style s, TaffyAlignContent align)
    {
        s.alignContent = align;
        return s;
    }

    // Overflow.
    public static Style OverflowX(this Style s, TaffyOverflow overflow)
    {
        s.overflowX = overflow;
        return s;
    }

    public static Style OverflowY(this Style s, TaffyOverflow overflow)
    {
        s.overflowY = overflow;
        return s;
    }

    public static Style OverflowHidden(this Style s)
    {
        s.overflowX = TaffyOverflow.Hidden;
        s.overflowY = TaffyOverflow.Hidden;
        return s;
    }

    public static Style OverflowScroll(this Style s)
    {
        s.overflowX = TaffyOverflow.Scroll;
        s.overflowY = TaffyOverflow.Scroll;
        return s;
    }

    public static Style OverflowXHidden(this Style s)
    {
        s.overflowX = TaffyOverflow.Hidden;
        return s;
    }

    public static Style OverflowYHidden(this Style s)
    {
        s.overflowY = TaffyOverflow.Hidden;
        return s;
    }

    public static Style OverflowXScroll(this Style s)
    {
        s.overflowX = TaffyOverflow.Scroll;
        return s;
    }

    public static Style OverflowYScroll(this Style s)
    {
        s.overflowY = TaffyOverflow.Scroll;
        return s;
    }

    // Auto: scrolls, and reserves room for the scrollbar, only while the content does not fit (CSS `overflow: auto`).
    // Scroll always reserves it, even when there is nothing to scroll. Prefer Auto unless something has to line up
    // with the gutter, like a table header over its rows.

    public static Style OverflowAuto(this Style s)
    {
        s.overflowX = TaffyOverflow.Auto;
        s.overflowY = TaffyOverflow.Auto;
        return s;
    }

    public static Style OverflowXAuto(this Style s)
    {
        s.overflowX = TaffyOverflow.Auto;
        return s;
    }

    public static Style OverflowYAuto(this Style s)
    {
        s.overflowY = TaffyOverflow.Auto;
        return s;
    }

    // Text and colors, which the components read.
    public static Style TextColor(this Style s, Color? color)
    {
        s.color = color;
        return s;
    }

    public static Style Bg(this Style s, Color color)
    {
        s.backgroundColor = color;
        return s;
    }

    public static Style Font(this Style s, GameFont font)
    {
        s.fontSize = font;
        return s;
    }

    public static Style Anchor(this Style s, TextAnchor anchor)
    {
        s.textAnchor = anchor;
        return s;
    }

    // Text. The sizes are the game's three fonts; the alignment methods each set one half of the anchor, so
    // Box().TextMiddle().TextCenter() is MiddleCenter and TextCenter() alone keeps a vertical alignment set elsewhere.
    public static Style TextXs(this Style s)
    {
        s.fontSize = GameFont.Tiny;
        return s;
    }

    public static Style TextSm(this Style s)
    {
        s.fontSize = GameFont.Small;
        return s;
    }

    public static Style TextMd(this Style s)
    {
        s.fontSize = GameFont.Medium;
        return s;
    }

    public static Style TextStart(this Style s)
    {
        s.textAlignX = 0;
        return s;
    }

    public static Style TextCenter(this Style s)
    {
        s.textAlignX = 1;
        return s;
    }

    public static Style TextEnd(this Style s)
    {
        s.textAlignX = 2;
        return s;
    }

    public static Style TextTop(this Style s)
    {
        s.textAlignY = 0;
        return s;
    }

    public static Style TextMiddle(this Style s)
    {
        s.textAlignY = 1;
        return s;
    }

    public static Style TextBottom(this Style s)
    {
        s.textAlignY = 2;
        return s;
    }

    public static Style TextNowrap(this Style s)
    {
        s.wordWrap = false;
        return s;
    }

    /// <summary>Applies <paramref name="apply" /> when <paramref name="condition" /> holds.</summary>
    public static Style When(this Style s, bool condition, Func<Style, Style> apply)
    {
        return condition ? apply(s) : s;
    }

    // Scale. Tailwind's spacing scale: a step is 4px, so W(4) is 16px and Gap(1) is 4px. Whole steps only; use the
    // methods above for anything finer.
    /// <summary>Pixels per step of the scale.</summary>
    public const float Spacing = 4f;

    private static float Steps(int step)
    {
        return step * Spacing;
    }

    public static Style W(this Style s, int step)
    {
        s.width = Steps(step);
        return s;
    }

    public static Style H(this Style s, int step)
    {
        s.height = Steps(step);
        return s;
    }

    public static Style Size(this Style s, int step)
    {
        s.width = Steps(step);
        s.height = Steps(step);
        return s;
    }

    public static Style MinW(this Style s, int step)
    {
        s.minWidth = Steps(step);
        return s;
    }

    public static Style MinH(this Style s, int step)
    {
        s.minHeight = Steps(step);
        return s;
    }

    public static Style MaxW(this Style s, int step)
    {
        s.maxWidth = Steps(step);
        return s;
    }

    public static Style MaxH(this Style s, int step)
    {
        s.maxHeight = Steps(step);
        return s;
    }

    public static Style Gap(this Style s, int step)
    {
        s.gap = Steps(step);
        return s;
    }

    public static Style GapX(this Style s, int step)
    {
        s.columnGap = Steps(step);
        return s;
    }

    public static Style GapY(this Style s, int step)
    {
        s.rowGap = Steps(step);
        return s;
    }

    public static Style P(this Style s, int step)
    {
        s.padding = Steps(step);
        return s;
    }

    public static Style Px(this Style s, int step)
    {
        s.paddingLeft = s.paddingRight = Steps(step);
        return s;
    }

    public static Style Py(this Style s, int step)
    {
        s.paddingTop = s.paddingBottom = Steps(step);
        return s;
    }

    public static Style Pt(this Style s, int step)
    {
        s.paddingTop = Steps(step);
        return s;
    }

    public static Style Pr(this Style s, int step)
    {
        s.paddingRight = Steps(step);
        return s;
    }

    public static Style Pb(this Style s, int step)
    {
        s.paddingBottom = Steps(step);
        return s;
    }

    public static Style Pl(this Style s, int step)
    {
        s.paddingLeft = Steps(step);
        return s;
    }

    public static Style M(this Style s, int step)
    {
        s.margin = Steps(step);
        return s;
    }

    public static Style Mx(this Style s, int step)
    {
        s.marginLeft = s.marginRight = Steps(step);
        return s;
    }

    public static Style My(this Style s, int step)
    {
        s.marginTop = s.marginBottom = Steps(step);
        return s;
    }

    public static Style Mt(this Style s, int step)
    {
        s.marginTop = Steps(step);
        return s;
    }

    public static Style Mr(this Style s, int step)
    {
        s.marginRight = Steps(step);
        return s;
    }

    public static Style Mb(this Style s, int step)
    {
        s.marginBottom = Steps(step);
        return s;
    }

    public static Style Ml(this Style s, int step)
    {
        s.marginLeft = Steps(step);
        return s;
    }
}