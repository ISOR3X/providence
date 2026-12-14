using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static class SelectMenuComponent
{
    private const int SelectMenuRows = 10;

    // The button fills the popover's anchor, which is what a caller's style sizes.
    private static readonly Style SelectTriggerStyle = Box().Grow();

    // Shrinks with the popover, so that it is the list that scrolls and not the search box with it.
    private static readonly Style SelectMenuStyle = Column(GenUI.GapTiny).MinH(0f).Shrink();

    private static readonly Style SelectRowStyle =
        Row(GenUI.GapSmall).WFull().HFull().ItemsCenter().PX(GenUI.GapSmall);

    private static readonly Style SelectLabelStyle = Box().Flex1().MinW(0f).NoWrap().Anchor(TextAnchor.MiddleLeft);

    private static readonly Style SelectDisabledLabelStyle =
        SelectLabelStyle.Merge(new Style()).TextColor(ColoredText.SubtleGrayColor);

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A button that shows the selected item and opens a menu of all of them under it, with a search box. Up and
        ///     Down move the highlight, Enter picks it, and Esc closes the menu.
        ///     <code>
        /// b.SelectMenu(stuffs, thing.Stuff, s => s.LabelCap, SetStuff, icon: s => s.uiIcon);
        /// </code>
        ///     The items are listed in the order given. They are only gone through while the menu is open, and once each
        ///     time it is opened, so a query can be passed as it is.
        /// </summary>
        /// <param name="selected">
        ///     What the button shows and the menu marks; with null, the button shows
        ///     <paramref name="placeholder" />.
        /// </param>
        /// <param name="disabledReason">Why an item cannot be picked, shown on it; null if it can.</param>
        /// <param name="style">Sizes the component; the button fills its width.</param>
        /// <param name="menuWidth">
        ///     How wide the menu is; null makes it as wide as the button. Labels too long for it are cut off.
        /// </param>
        public UINode SelectMenu<T>(
            IEnumerable<T> items,
            T? selected,
            Func<T, string> label,
            Action<T> onSelect,
            Func<T, Texture?>? icon = null,
            Func<T, Color>? iconColor = null,
            Func<T, string?>? tooltip = null,
            Func<T, string?>? disabledReason = null,
            string placeholder = "Select...",
            bool disabled = false,
            ComponentSize size = ComponentSize.Default,
            ComponentVariant variant = ComponentVariant.Soft,
            Style? style = null,
            float? menuWidth = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            var menu = new SelectMenuParts<T>(items, selected, label, onSelect, icon, iconColor, tooltip,
                disabledReason);

            // Always a set width: only the rows in view are built, so one taken from the content would change on
            // scrolling.
            return branch.Popover(
                (t, popover) => t.Button(selected is null ? placeholder : label(selected),
                    selected is null ? null : icon?.Invoke(selected),
                    selected is null ? null : iconColor?.Invoke(selected),
                    _ => popover.Toggle(), disabled: disabled, size: size, variant: variant,
                    style: SelectTriggerStyle, id: "trigger"),
                menu.Draw, width: menuWidth, matchTriggerWidth: menuWidth == null, style: style, id: key);
        }
    }

    /// <summary>What one build of a select menu was given, for the menu to be drawn with while it is open.</summary>
    private sealed class SelectMenuParts<T>(
        IEnumerable<T> items,
        T? selected,
        Func<T, string> label,
        Action<T> onSelect,
        Func<T, Texture?>? icon,
        Func<T, Color>? iconColor,
        Func<T, string?>? tooltip,
        Func<T, string?>? disabledReason)
    {
        public void Draw(UIBranch panel, PopoverHandle popover)
        {
            var state = panel.UpsertState("select", () => new SelectMenuState<T>(items, label, selected));
            popover.KeyPressed = key => Key(state, popover, key);

            panel.Div(menu =>
            {
                menu.Input(state.Query, state.Search, placeholder: "Search", autoFocus: true, style: Box().WFull());
                menu.Div().H(1f).MY(4f).Paint(r =>
                {
                    Widgets.DrawBoxSolid(r, ProfilerGui.SurfaceBorder);
                });
                menu.List(state.Shown, (row, index) => DrawRow(row, state.Items[index], state.Labels[index]),
                    rowNode: (node, index, at) => Wire(node, state, popover, index, at),
                    emptyText: "No results", style: Box().GapY(0f).Merge(ListComponent.ListMaxItems(SelectMenuRows)),
                    handle: state.List);
            }, style: SelectMenuStyle);
        }

        private void DrawRow(UIBranch row, T item, string text)
        {
            var enabled = disabledReason?.Invoke(item) == null;
            row.Div(content =>
            {
                if (icon?.Invoke(item) is { } texture) content.Icon(texture, iconColor?.Invoke(item));
                content.Text(text, enabled ? SelectLabelStyle : SelectDisabledLabelStyle);
                if (selected is not null && EqualityComparer<T>.Default.Equals(item, selected))
                    content.Icon(Widgets.CheckboxOnTex);
            }, style: SelectRowStyle);
        }

        private void Wire(UINode node, SelectMenuState<T> state, PopoverHandle popover, int index, int at)
        {
            var item = state.Items[index];
            node.Paint(r =>
            {
                if (at == state.Highlight) Widgets.DrawHighlight(r);
            });
            node.OnHover(_ => state.Hover(at, UI.MousePositionOnUIInverted));
            node.OnClick(_ => Choose(state, popover, at));
            if (disabledReason != null || tooltip != null)
                node.Tooltip(() => disabledReason?.Invoke(item) ?? tooltip?.Invoke(item));
        }

        private bool Key(SelectMenuState<T> state, PopoverHandle popover, KeyCode key)
        {
            switch (key)
            {
                case KeyCode.DownArrow:
                case KeyCode.UpArrow:
                    state.Move(key == KeyCode.DownArrow ? 1 : -1, item => disabledReason?.Invoke(item) == null);
                    return true;
                case KeyCode.Return:
                    Choose(state, popover, state.Highlight);
                    return true;
                default:
                    return false;
            }
        }

        private void Choose(SelectMenuState<T> state, PopoverHandle popover, int at)
        {
            if (at < 0 || at >= state.Shown.Count) return;
            var item = state.Items[state.Shown[at]];
            if (disabledReason?.Invoke(item) != null) return;

            // The click of a float menu's option, in place of the sound of dismissing it.
            SoundDefOf.Click.PlayOneShotOnCamera();
            popover.Close(silent: true);
            onSelect(item);
        }
    }
}

/// <summary>What an open select menu remembers: what was typed, what that leaves and which of it is highlighted.</summary>
internal sealed class SelectMenuState<T> : HighlightState
{
    /// <summary>The label of each item, without rich text tags.</summary>
    public readonly string[] Labels;

    public readonly T[] Items;
    public readonly ListComponent.ListHandle List = new();

    /// <summary>The indices into <see cref="Items" /> of those the search leaves.</summary>
    public readonly List<int> Shown = [];

    public string Query = "";

    public SelectMenuState(IEnumerable<T> items, Func<T, string> label, T? selected)
    {
        Items = items.ToArray();
        Labels = Array.ConvertAll(Items, item => label(item).StripTags());
        Show();
        // Highlight is a position in Shown; with nothing selected, Enter picks the first.
        Highlight = 0;

        var at = selected is null ? -1 : Array.IndexOf(Items, selected);
        if (at < 0) return;
        Highlight = at;
        List.ScrollIntoView(at);
    }

    public void Search(string query)
    {
        Query = query;
        Show();
        Highlight = 0;
        List.ScrollToTop(0);
    }

    /// <summary>Moves the highlight to the next item that can be picked, going round at the ends.</summary>
    public void Move(int by, Func<T, bool> enabled)
    {
        if (Step(by, Shown.Count, at => enabled(Items[Shown[at]]))) List.ScrollIntoView(Highlight);
    }

    private void Show()
    {
        Shown.Clear();
        for (var i = 0; i < Items.Length; i++)
            if (Labels[i].IndexOf(Query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                Shown.Add(i);
    }
}
