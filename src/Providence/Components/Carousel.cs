using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentCarousel
{
    // The Large button has wide side padding, which a box cannot be narrower than: without clearing it the button would
    // grow past this width and leave its label no room.
    // The list gets the gap and nothing else of the root's style. Its viewport must not centre or align its content:
    // content wider than the viewport would then overflow on both sides, and the part overflowing to the left cannot
    // be scrolled to, which puts scroll positions out of step with the items.
    private static readonly StyleCache<float> ListGapStyles = new(gap => Box().Gap(gap));

    // The same for a block carousel, whose list fills the room the arrows leave: a flex basis of 0 replaces the width of all its items,
    // and the minimum width of 0 lets it be narrower than its content, which is what scrolls.
    private static readonly StyleCache<float> BlockListGapStyles = new(gap => Box().Gap(gap).Flex1().MinWidth(0f));

    private static readonly Style ArrowStyle = Box().Width(Widgets.BackButtonHeight).PadX(0f);

    /// <summary>
    ///     A <see cref="Components.HorizontalList{T}" /> with a button on either side that steps it one item at a time.
    ///     <para>
    ///         With <paramref name="selected" /> and <paramref name="onSelect" /> the items are selectable: the carousel
    ///         paints the hover and selected highlight, a click on an item calls <paramref name="onSelect" />, the buttons
    ///         cycle the selection, and the list scrolls to keep it in view. The caller owns the selection.
    ///         Without them the buttons only scroll.
    ///     </para>
    ///     <para>
    ///         With <paramref name="loop" /> the buttons wrap around at either end instead of being disabled there.
    ///         <paramref name="onHover" /> is called every frame the mouse is over an item, for tooltips.
    ///         With <paramref name="block" /> the carousel is as wide as its parent, as with a block button, and the list takes
    ///         the room the arrows leave instead of showing every item or <paramref name="maxItemsVisibleAtOnce" /> of
    ///         them.
    ///     </para>
    /// </summary>
    public static UINode Carousel<T>(
        this UIBranch b,
        IReadOnlyList<T> items,
        Action<UIBranch, T> drawItem,
        float itemWidth = UIUtility.ButtonHeight,
        int? maxItemsVisibleAtOnce = null,
        Func<T, string>? itemKey = null,
        int? selected = null,
        Action<int>? onSelect = null,
        bool loop = true,
        Action<Rect, T>? onHover = null,
        bool block = false,
        Style? style = null,
        string? id = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        var key = UIBranch.ResolveKey(id, file, line);
        var baseStyle = Row(GenUI.GapTiny).ItemsCenter().Shrink(0f).GapX(GenUI.GapTiny);
        // Like a block button, a block carousel takes the width of its parent, but never more than it needs: wider than
        // its arrows and every item it would only leave the items to one side and the arrows far from them.
        if (block)
        {
            var gap = style?.gap?.Width.value ?? GenUI.GapTiny;
            var contentWidth = items.Count * itemWidth + Math.Max(0, items.Count - 1) * gap;
            baseStyle = baseStyle.WidthFull().MaxWidth(2f * ArrowStyle.width!.Value.value + 2f * gap + contentWidth);
        }

        var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

        return b.Div(row =>
        {
            var handle = row.UpsertState("handle", () => new HorizontalListHandle());
            var count = items.Count;

            var selecting = onSelect != null && selected is >= 0 && selected < count;

            // Bring a new selection into view, however it came about (a button, a click on an item, outside code).
            // Not done while the user is merely scrolling. Retried until the list has been drawn once.
            if (selecting && handle.LastRevealed != selected && handle.ScrollIntoView(selected!.Value))
                handle.LastRevealed = selected;

            var canBack = selecting ? loop ? count > 1 : selected > 0 : handle.CanScrollBack;
            var canForward = selecting ? loop ? count > 1 : selected < count - 1 : handle.CanScrollForward;
            if (!selecting && loop) canBack = canForward = handle.CanScrollBack || handle.CanScrollForward;

            void Step(int direction)
            {
                if (selecting)
                {
                    var next = selected!.Value + direction;
                    next = loop ? (next % count + count) % count : Mathf.Clamp(next, 0, count - 1);
                    onSelect!(next);
                    return;
                }

                var can = direction < 0 ? handle.CanScrollBack : handle.CanScrollForward;
                if (can) handle.ScrollBy(direction);
                else if (loop) handle.ScrollIntoView(direction < 0 ? count - 1 : 0);
            }

            // Paints behind each item.
            Func<T, int, Action<Rect>?> itemDraw = (item, index) => r =>
            {
                Widgets.DrawLightHighlight(r);
                Widgets.DrawHighlightIfMouseover(r);
                if (selecting && index == selected) Widgets.DrawHighlightSelected(r);
                if (selecting) MouseoverSounds.DoRegion(r);
            };

            // Handles the mouse on each item.
            void ItemNode(UINode node, T item, int index)
            {
                if (selecting) node.OnClick(_ => onSelect!(index));
                if (onHover != null) node.OnHover(r => onHover(r, item));
            }

            row.Button("◀", onClick: _ => Step(-1), variant: ComponentVariant.Ghost, disabled: !canBack,
                size: ComponentSize.Large, style: ArrowStyle);

            row.HorizontalList(items, drawItem, itemWidth, maxItemsVisibleAtOnce, itemKey, itemDraw: itemDraw, itemNode: ItemNode,
                handle: handle, style: (block ? BlockListGapStyles : ListGapStyles).Get(mergedStyle.gap?.Width.value ?? 0f));

            row.Button("▶", onClick: _ => Step(1), variant: ComponentVariant.Ghost, disabled: !canForward,
                size: ComponentSize.Large, style: ArrowStyle);
        }, style: mergedStyle, id: key);
    }
}