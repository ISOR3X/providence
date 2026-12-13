using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private const float SelectMenuMinWidth = 220f;
    private const int SelectMenuRows = 10;

    // The button fills the popover's anchor, which is what a caller's style sizes.
    private static readonly Style SelectTriggerStyle = Box().Grow();

    // Shrinks with the popover, so that it is the list that scrolls and not the search box with it.
    private static readonly StyleCache<float> SelectMenuStyles = new(width =>
        Column(GenUI.GapTiny).W(width).MinH(0f).Shrink());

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
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            var menu = new SelectMenuParts<T>(items, selected, label, onSelect, icon, iconColor, tooltip,
                disabledReason);

            return branch.Popover(
                (t, popover) => t.Button(selected is null ? placeholder : label(selected),
                    selected is null ? null : icon?.Invoke(selected),
                    selected is null ? null : iconColor?.Invoke(selected),
                    _ => popover.Toggle(), disabled: disabled, size: size, variant: variant,
                    style: SelectTriggerStyle, id: "trigger"),
                menu.Draw, style: style, id: key);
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
            popover.Accept = () => Choose(state, popover, state.Highlight);

            var width = Mathf.Round(Mathf.Max(SelectMenuMinWidth, popover.Anchor.width) - 2f * GenUI.GapSmall);
            panel.Div(menu =>
            {
                menu.Input(state.Query, state.Search, placeholder: "Search", autoFocus: true, style: Box().WFull());
                menu.List(state.Shown, (row, index) => DrawRow(row, state.Items[index], state.Labels[index]),
                    rowNode: (node, index, at) => Wire(node, state, popover, index, at),
                    emptyText: "No results", style: ListMaxItems(SelectMenuRows),
                    handle: state.List);
            },
                // Drawn before the search box, which would otherwise take the arrow keys for its cursor.
                _ => ReadArrows(state),
                style: SelectMenuStyles.Get(width));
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

        private void ReadArrows(SelectMenuState<T> state)
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;

            var by = e.keyCode switch { KeyCode.DownArrow => 1, KeyCode.UpArrow => -1, _ => 0 };
            if (by == 0) return;

            state.Move(by, item => disabledReason?.Invoke(item) == null);
            e.Use();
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
internal sealed class SelectMenuState<T>
{
    private Vector2 _mouse;

    /// <summary>The label of each item, without rich text tags.</summary>
    public readonly string[] Labels;

    public readonly T[] Items;
    public readonly Components.ListHandle List = new();

    /// <summary>The indices into <see cref="Items" /> of those the search leaves.</summary>
    public readonly List<int> Shown = [];

    /// <summary>The position in <see cref="Shown" /> that Enter picks.</summary>
    public int Highlight;

    public string Query = "";

    public SelectMenuState(IEnumerable<T> items, Func<T, string> label, T? selected)
    {
        Items = items.ToArray();
        Labels = Array.ConvertAll(Items, item => label(item).StripTags());
        Show();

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
        var at = Highlight;
        for (var tried = 0; tried < Shown.Count; tried++)
        {
            at = (at + by + Shown.Count) % Shown.Count;
            if (!enabled(Items[Shown[at]])) continue;

            Highlight = at;
            List.ScrollIntoView(at);
            return;
        }
    }

    /// <summary>
    ///     The mouse is over a row. It takes the highlight only once it moves, so that a mouse at rest does not take it
    ///     back from the arrow keys, or from the top of new search results.
    /// </summary>
    public void Hover(int at, Vector2 mouse)
    {
        if (mouse == _mouse) return;
        _mouse = mouse;
        Highlight = at;
    }

    private void Show()
    {
        Shown.Clear();
        for (var i = 0; i < Items.Length; i++)
            if (Labels[i].IndexOf(Query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                Shown.Add(i);
    }
}
