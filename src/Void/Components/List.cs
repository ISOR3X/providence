using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Void.Native;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    // How many rows the list guesses are in view before it has been drawn once and measured, when its style says
    // nothing about its height.
    private const int ListFirstFrameRows = 20;

    private static readonly Style EmptyListStyle =
        Box().TextColor(ColoredText.SubtleGrayColor).Anchor(TextAnchor.MiddleLeft).NoWrap().Height(UIUtility.ButtonHeight);

    private static readonly StyleCache<(float itemHeight, float topMargin)> ListRowStyles = new(k =>
        Box().WidthFull().Height(k.itemHeight).Shrink(0f).MarginTop(k.topMargin));

    private static readonly StyleCache<(float contentHeight, float gap)> ListContentStyles = new(k =>
        Column(k.gap).WidthFull().Height(k.contentHeight).Shrink(0f));

    // As tall as all its rows, and shrinking when a parent or a max height gives it less. A style given to the list is
    // merged over this.
    private static readonly StyleCache<float> ListViewportStyles = new(contentHeight =>
        Box().WidthFull().Height(contentHeight).Shrink(1f).MinHeight(0f).OverflowXHidden().OverflowYAuto());

    private static readonly StyleCache<(int items, float itemHeight)> ListMaxItemsStyles = new(k =>
        Box().MaxHeight(ListHeight(k.items, k.itemHeight)));

    /// <summary>
    ///     The height of <paramref name="items" /> rows of <paramref name="itemHeight" /> with <paramref name="gap" />
    ///     between them.
    /// </summary>
    public static float ListHeight(int items, float itemHeight, float gap = 0f)
    {
        return items <= 0 ? 0f : items * itemHeight + (items - 1) * gap;
    }

    /// <summary>
    ///     A style that keeps a list (rows without a gap) at most <paramref name="items" /> rows tall: shorter lists
    ///     are as tall as their rows. Cached per size, so it can be asked for every frame.
    /// </summary>
    public static Style ListMaxItems(int items, float itemHeight = UIUtility.ButtonHeight)
    {
        return ListMaxItemsStyles.Get((items, itemHeight));
    }

    // The length of a dimension in pixels, or null when it is automatic, a percentage or not set.
    internal static float? Pixels(TaffyDimension? dimension)
    {
        return dimension is { } d && d.Unit == TaffyUnit.Length ? d.value : null;
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A scrollable list that only builds the rows in view (plus <paramref name="overscan" /> on either side).
        ///     All rows share <paramref name="itemHeight" />. Rows outside the view are removed, so they should not keep
        ///     state of their own.
        ///     <para>
        ///         The list is as tall as its rows, and takes its size from <paramref name="style" /> like any other
        ///         component: give it a <c>Height</c>, a <c>MaxHeight</c> (<see cref="ListMaxItems" /> for a number of
        ///         rows) or <c>Flex1().MinHeight(0f)</c> to fill the space a parent has left. A list of very many rows
        ///         without one is as tall as all of them, and builds all of them.
        ///     </para>
        ///     <para>
        ///         <paramref name="drawRow" /> gives a row something to paint behind its content, for rows that want a
        ///         background of their own (zebra, hover, selection). It gets the row's rect, the item and its index.
        ///         <paramref name="onRowClick" /> is called when a row is clicked, and <paramref name="onRowHover" /> on every
        ///         repaint while the mouse is over one. A button or other clickable in the row takes its own clicks first.
        ///     </para>
        ///     <paramref name="emptyText" /> is shown instead of the rows when there are none.
        ///     TODO: Sounds on row hover
        /// </summary>
        public UINode List<T>(
            IReadOnlyList<T> items,
            Action<UIBranch, T> drawItem,
            float itemHeight = UIUtility.ButtonHeight,
            Func<T, string>? itemKey = null,
            Action<Rect, T, int>? drawRow = null,
            Action<ClickEvent, T, int>? onRowClick = null,
            Action<Rect, T, int>? onRowHover = null,
            Func<T, string?>? rowTooltip = null,
            string emptyText = "No results available.",
            int overscan = 2,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var count = items.Count;
            var gapY = style?.gap?.Height.value ?? 0f;
            var step = itemHeight + gapY;

            var contentHeight = count > 0 ? ListHeight(count, itemHeight, gapY) : itemHeight;

            // What is in view before there is a measurement: what the style says, else a screenful.
            var guessedHeight = Math.Min(contentHeight,
                Pixels(style?.height) ?? Pixels(style?.maxHeight) ?? ListFirstFrameRows * step);

            return branch.Div(viewport =>
            {
                // The scroll position as of the previous frame's draw. On the very first build there is none yet,
                // and the guess is the best idea of what is visible.
                var scroll = viewport.GetState<ScrollState>("scroll");
                var scrollY = scroll?.pos.y ?? 0f;
                var windowHeight = scroll is { VisibleRect.height: > 0f } ? scroll.VisibleRect.height : guessedHeight;

                // The saved position can lie beyond the content now (rows were filtered away). While the list does
                // not scroll at all, the scroll view never runs to correct it, so the state would stay stale and
                // the window of rows built from it would be past the end: nothing built, not even the empty text.
                var maxScroll = Mathf.Max(0f, contentHeight - windowHeight);
                if (scrollY > maxScroll)
                {
                    scrollY = maxScroll;
                    if (scroll != null) scroll.pos.y = scrollY;
                }

                var first = 0;
                var last = count - 1;
                if (count > 0)
                {
                    first = Mathf.Max(0, Mathf.FloorToInt(scrollY / step) - overscan);
                    last = Mathf.Min(count - 1, Mathf.CeilToInt((scrollY + windowHeight) / step) + overscan);
                }

                // The first row built is pushed down by the rows above it that are not built.
                var rowStyle = ListRowStyles.Get((itemHeight, 0f));
                var firstRowStyle = ListRowStyles.Get((itemHeight, first * step));

                // The content keeps the full height of all rows, so the scroll view is sized as if they were all there.
                viewport.Div(content =>
                {
                    if (count == 0)
                    {
                        content.Text(emptyText, EmptyListStyle);
                        return;
                    }

                    for (var i = first; i <= last; i++)
                    {
                        var item = items[i];
                        var index = i;
                        var rowNode = content.Div(row => drawItem(row, item),
                            drawRow == null ? null : r => drawRow(r, item, index),
                            style: i == first ? firstRowStyle : rowStyle, id: itemKey?.Invoke(item) ?? $"i{i}");
                        if (onRowClick != null) rowNode.OnClick(e => onRowClick(e, item, index));
                        if (onRowHover != null) rowNode.OnHover(r => onRowHover(r, item, index));
                        if (rowTooltip != null) rowNode.Tooltip(() => rowTooltip(item));
                    }
                }, style: ListContentStyles.Get((contentHeight, gapY)));
            }, style: (style ?? new Style()).Merge(ListViewportStyles.Get(contentHeight)), id: key);
        }
    }
}
