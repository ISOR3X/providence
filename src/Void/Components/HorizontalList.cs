using System.Runtime.CompilerServices;
using UnityEngine;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private static readonly StyleCache<(float itemWidth, float leftMargin)> HorizontalListItemStyles = new(k =>
        Box().HeightFull().Width(k.itemWidth).Shrink(0f).MarginLeft(k.leftMargin));

    private static readonly StyleCache<(float contentWidth, float gap)> HorizontalListContentStyles = new(k =>
        Row(k.gap).HeightFull().Width(k.contentWidth).Shrink(0f));

    private static readonly StyleCache<float> HorizontalListViewportStyles = new(width =>
        Box().HeightFull().Width(width).Shrink(0f).OverflowYHidden().OverflowXScroll());

    extension(UIBranch branch)
    {
        /// <summary>
        ///     The horizontal counterpart of <see cref="List{T}" />: a scrollable row that only builds the items in view
        ///     (plus <paramref name="overscan" /> on either side). All items share <paramref name="itemWidth" />. Items
        ///     outside the view are removed, so they should not keep state of their own.
        ///     <para>
        ///         <paramref name="itemDraw" /> gives an item something to paint behind its content (hover, selection). It
        ///         gets the item and its index.
        ///         <paramref name="itemNode" /> gets each item's node, to set its click and hover handlers on.
        ///     </para>
        /// </summary>
        public UINode HorizontalList<T>(
            IReadOnlyList<T> items,
            Action<UIBranch, T> drawItem,
            float itemWidth = UIUtility.ButtonHeight,
            int? maxItemsVisibleAtOnce = null,
            Func<T, string>? itemKey = null,
            int overscan = 2,
            Func<T, int, Action<Rect>?>? itemDraw = null,
            Action<UINode, T, int>? itemNode = null,
            HorizontalListHandle? handle = null,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var count = items.Count;
            var gapX = style?.gap?.Width.value ?? 0f;
            var step = itemWidth + gapX;

            var contentWidth = count > 0 ? count * itemWidth + (count - 1) * gapX : itemWidth;
            var visibleItems = Mathf.Clamp(count, 1, maxItemsVisibleAtOnce ?? Math.Max(count, 1));
            var viewportWidth = visibleItems * itemWidth + Math.Max(0, visibleItems - 1) * gapX;

            return branch.Div(viewport =>
            {
                // The scroll position as of the previous frame's draw; on the first build the declared width is the
                // best guess of what is visible.
                var scroll = viewport.GetState<ScrollState>("scroll");
                var scrollX = scroll?.pos.x ?? 0f;
                var windowWidth = scroll is { VisibleRect.width: > 0f } ? scroll.VisibleRect.width : viewportWidth;

                // The saved position can lie beyond the content now; see List.
                var maxScroll = Mathf.Max(0f, contentWidth - windowWidth);
                if (scrollX > maxScroll)
                {
                    scrollX = maxScroll;
                    if (scroll != null) scroll.pos.x = scrollX;
                }

                if (handle != null)
                {
                    handle.Scroll = scroll;
                    handle.Step = step;
                    handle.ItemWidth = itemWidth;
                    handle.View = windowWidth;
                    handle.MaxScroll = contentWidth - windowWidth;
                }

                var first = 0;
                var last = count - 1;
                if (count > 0)
                {
                    first = Mathf.Max(0, Mathf.FloorToInt(scrollX / step) - overscan);
                    last = Mathf.Min(count - 1, Mathf.CeilToInt((scrollX + windowWidth) / step) + overscan);
                }

                // The first item built is pushed right by the items before it that are not built.
                var itemStyle = HorizontalListItemStyles.Get((itemWidth, 0f));
                var firstItemStyle = HorizontalListItemStyles.Get((itemWidth, first * step));

                // The content keeps the full width of all items, so the scroll view is sized as if they were all there.
                viewport.Div(content =>
                {
                    if (count == 0)
                    {
                        content.Text("No results available.", EmptyListStyle);
                        return;
                    }

                    for (var i = first; i <= last; i++)
                    {
                        var item = items[i];
                        var cellNode = content.Div(cell => drawItem(cell, item), itemDraw?.Invoke(item, i),
                            style: i == first ? firstItemStyle : itemStyle, id: itemKey?.Invoke(item) ?? $"i{i}");
                        itemNode?.Invoke(cellNode, item, i);
                    }
                }, style: HorizontalListContentStyles.Get((contentWidth, gapX)));
            }, style: (style ?? new Style()).Merge(HorizontalListViewportStyles.Get(viewportWidth)), id: key);
        }
    }

    /// <summary>
    ///     Lets whoever owns a <see cref="HorizontalList{T}" /> move it by items. The list fills it in as it builds, so it
    ///     describes the previous frame's layout, and does nothing until the list has been drawn once.
    /// </summary>
    public sealed class HorizontalListHandle
    {
        internal float ItemWidth;

        /// <summary>
        ///     Whatever the owner wants to remember between frames; the carousel keeps the index it last scrolled to here.
        /// </summary>
        public int? LastRevealed;

        internal float MaxScroll;
        internal ScrollState? Scroll;
        internal float Step;
        internal float View;

        /// <summary>
        ///     Whether the list has been drawn yet, so it can be scrolled.
        /// </summary>
        public bool IsReady => Scroll != null && Step > 0f;

        public bool CanScrollBack => Scroll is { } s && s.pos.x > 0.5f;

        public bool CanScrollForward => Scroll is { } s && s.pos.x < MaxScroll - 0.5f;

        /// <summary>
        ///     Scrolls the least amount that brings item <paramref name="index" /> fully into view. Returns false if
        ///     the list cannot be scrolled yet.
        /// </summary>
        public bool ScrollIntoView(int index)
        {
            if (Scroll is not { } s || Step <= 0f) return false;

            var start = index * Step;
            var end = start + ItemWidth;
            var x = s.pos.x;
            if (start < x) x = start;
            else if (end > x + View) x = end - View;

            s.pos.x = Mathf.Clamp(x, 0f, Mathf.Max(0f, MaxScroll));
            return true;
        }

        /// <summary>
        ///     Scrolls by <paramref name="items" /> items (negative goes back), landing on an item boundary.
        /// </summary>
        public void ScrollBy(int items)
        {
            if (Scroll is not { } s || Step <= 0f) return;
            var target = (Mathf.Round(s.pos.x / Step) + items) * Step;
            s.pos.x = Mathf.Clamp(target, 0f, Mathf.Max(0f, MaxScroll));
        }
    }
}