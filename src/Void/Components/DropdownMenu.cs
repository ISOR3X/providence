using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

internal enum MenuItemKind
{
    Action,
    Checkbox,
    Header,
    Separator
}

/// <summary>
///     A row of a dropdown menu: something to do, or with <see cref="Children" /> a submenu. An item with neither cannot
///     be picked, which is how a menu says that there is nothing to offer. <see cref="Checkbox" />,
///     <see cref="Header" /> and <see cref="Separator" /> make the other rows.
/// </summary>
public sealed record MenuItem(string Label, Action? OnSelect = null)
{
    internal MenuItemKind Kind { get; init; }
    internal Func<bool>? IsOn { get; init; }
    internal Action<bool>? Set { get; init; }

    /// <summary>The items of the submenu this item opens.</summary>
    public IReadOnlyList<MenuItem>? Children { get; init; }

    public Texture? Icon { get; init; }

    /// <summary>What the icon is tinted with; unset, it is not.</summary>
    public Color? IconColor { get; init; }

    public string? Tooltip { get; init; }

    /// <summary>Why the item cannot be picked, shown on it; null if it can.</summary>
    public string? DisabledReason { get; init; }

    /// <summary>A line between groups of items.</summary>
    public static MenuItem Separator { get; } = new("") { Kind = MenuItemKind.Separator };

    /// <summary>A title over a group of items.</summary>
    public static MenuItem Header(string label)
    {
        return new MenuItem(label) { Kind = MenuItemKind.Header };
    }

    /// <summary>
    ///     A setting with a checkbox, drawn from <paramref name="isOn" /> every frame. Picking it keeps the menu open,
    ///     so several can be toggled in one go.
    /// </summary>
    public static MenuItem Checkbox(string label, Func<bool> isOn, Action<bool> set)
    {
        return new MenuItem(label) { Kind = MenuItemKind.Checkbox, IsOn = isOn, Set = set };
    }

    internal bool Enabled => DisabledReason == null && Kind switch
    {
        MenuItemKind.Action => OnSelect != null || Children != null,
        MenuItemKind.Checkbox => true,
        _ => false
    };
}

public static class DropdownMenuComponent
{
    private const float MenuMinWidth = 180f;

    private static readonly Style MenuStyle = Column(GenUI.GapTiny).MinW(MenuMinWidth).Shrink(0f);

    private static readonly Style MenuRowStyle =
        Row(GenUI.GapSmall).H(UIUtility.ButtonHeight).Shrink(0f).Grow().ItemsCenter().PX(GenUI.GapSmall);

    private static readonly Style MenuLabelStyle = Box().Grow().NoWrap().Anchor(TextAnchor.MiddleLeft);

    private static readonly Style MenuDisabledLabelStyle =
        MenuLabelStyle.Merge(new Style()).TextColor(ColoredText.SubtleGrayColor);

    private static readonly Style MenuHeaderStyle =
        MenuDisabledLabelStyle.Merge(new Style()).H(UIUtility.ButtonHeight).Shrink(0f).PX(GenUI.GapSmall);

    private static readonly Style MenuSeparatorStyle = Box().H(1f).Shrink(0f).SelfStretch();

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A trigger with a menu that opens next to it. Clicking an item with children opens a submenu to its
        ///     side. Up and Down move the highlight, Right or Enter opens a submenu, Left or Esc closes it, and Enter
        ///     picks.
        ///     <code>
        /// b.DropdownMenu(
        ///     (t, menu) => t.HamburgerButton(menu.Toggle),
        ///     () => [new MenuItem("Save", Save), MenuItem.Checkbox("Hints", () => _hints, on => _hints = on)]);
        /// </code>
        /// </summary>
        /// <param name="trigger">
        ///     Builds what the menu belongs to, which opens and closes it with the handle, and returns that node.
        /// </param>
        /// <param name="items">What is in the menu; only asked for while it is open.</param>
        /// <param name="style">Merged over the style of what wraps the trigger.</param>
        public UINode DropdownMenu(Func<UIBranch, PopoverHandle, UINode> trigger,
            Func<IReadOnlyList<MenuItem>> items,
            PopoverSide side = PopoverSide.Bottom, PopoverAlign align = PopoverAlign.Start, Style? style = null,
            string? id = null, [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            return branch.Popover(trigger, (panel, popover) => new Menu(items(), popover, popover).Draw(panel), side,
                align, style: style, id: key);
        }
    }

    /// <summary>One menu, or submenu, as one build of it sees it.</summary>
    /// <param name="popover">The popover this menu is in.</param>
    /// <param name="root">The popover of the menu it all started from, which closes once something is picked.</param>
    private sealed class Menu(IReadOnlyList<MenuItem> items, PopoverHandle popover, PopoverHandle root)
    {
        /// <summary>The popover of each row that opens a submenu.</summary>
        private readonly PopoverHandle?[] _submenus = new PopoverHandle?[items.Count];

        private MenuState _state = null!;

        public void Draw(UIBranch panel)
        {
            _state = panel.UpsertState("menu", () => new MenuState(items, popover.ByKeyboard));
            popover.KeyPressed = Key;

            panel.Div(menu =>
            {
                for (var i = 0; i < items.Count; i++) Row(menu, i);
            }, style: MenuStyle);
        }

        private void Row(UIBranch menu, int at)
        {
            var item = items[at];
            var id = $"i{at}";
            switch (item.Kind)
            {
                case MenuItemKind.Separator:
                    menu.Div(draw: r => Widgets.DrawBoxSolid(r, ProfilerGui.SurfaceBorder), style: MenuSeparatorStyle,
                        id: id);
                    return;
                case MenuItemKind.Header:
                    menu.Text(item.Label, MenuHeaderStyle, id: id);
                    return;
            }

            if (item.Children is not { } children)
            {
                Wire(menu.Div(row => Content(row, item), style: MenuRowStyle, id: id), at);
                return;
            }

            menu.Popover((trigger, submenu) =>
                {
                    _submenus[at] = submenu;
                    var node = trigger.Div(row => Content(row, item), style: MenuRowStyle, id: "row");
                    Wire(node, at);
                    return node;
                },
                (panel, submenu) => new Menu(children, submenu, root).Draw(panel),
                PopoverSide.Right, id: id);
        }

        private static void Content(UIBranch row, MenuItem item)
        {
            if (item.Icon != null) row.Icon(item.Icon, item.IconColor);
            row.Text(item.Label, item.Enabled ? MenuLabelStyle : MenuDisabledLabelStyle);
            if (item.Kind == MenuItemKind.Checkbox)
                row.Icon(item.IsOn!() ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex, size: ComponentSize.Large);
            else if (item.Children != null)
                row.Text("▶");
        }

        private void Wire(UINode node, int at)
        {
            var item = items[at];
            node.Paint(r =>
            {
                // Only a repaint has the mouse where it is on screen.
                if (Event.current.type == EventType.Repaint && !Mouse.IsOver(r)) _state.Leave(at);
                if (at == _state.Highlight || _submenus[at] is { IsOpen: true }) Widgets.DrawHighlight(r);
            });
            node.OnHover(_ =>
            {
                if (item.Enabled) _state.Hover(at, UI.MousePositionOnUIInverted);
            });
            node.OnClick(_ =>
            {
                // As a trigger does: a second click closes what the first opened.
                if (_submenus[at] is { IsOpen: true } open) open.Close();
                else Activate(at, false);
            });
            if (item.DisabledReason != null || item.Tooltip != null)
                node.Tooltip(() => item.DisabledReason ?? item.Tooltip);
        }

        private void Activate(int at, bool byKeyboard)
        {
            if (at < 0 || at >= items.Count || !items[at].Enabled) return;

            var item = items[at];
            if (item.Children != null)
            {
                OpenSubmenu(at, byKeyboard);
            }
            else if (item.Kind == MenuItemKind.Checkbox)
            {
                var on = !item.IsOn!();
                (on ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
                item.Set!(on);
            }
            else
            {
                // The click of a float menu's option, in place of the sound of dismissing it.
                SoundDefOf.Click.PlayOneShotOnCamera();
                root.Close(true);
                item.OnSelect!();
            }
        }

        /// <summary>Opens the submenu of a row, if it has one, and closes those of the other rows.</summary>
        private void OpenSubmenu(int at, bool byKeyboard)
        {
            for (var i = 0; i < _submenus.Length; i++)
                if (i != at)
                    _submenus[i]?.Close(true);

            if (_submenus[at] is not { IsOpen: false } submenu) return;
            submenu.ByKeyboard = byKeyboard;
            submenu.Open();
        }

        private bool HighlightsSubmenu()
        {
            return _state.Highlight >= 0 && _state.Highlight < items.Count && items[_state.Highlight].Children != null;
        }

        private bool Key(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.DownArrow:
                case KeyCode.UpArrow:
                    _state.Move(items, key == KeyCode.DownArrow ? 1 : -1);
                    foreach (var submenu in _submenus) submenu?.Close(true);
                    return true;
                case KeyCode.RightArrow:
                    if (HighlightsSubmenu()) Activate(_state.Highlight, true);
                    return true;
                case KeyCode.Return:
                    Activate(_state.Highlight, true);
                    return true;
                case KeyCode.LeftArrow when popover != root:
                    popover.Close();
                    return true;
                default:
                    return false;
            }
        }
    }
}

/// <summary>What an open menu remembers: which item is highlighted.</summary>
internal sealed class MenuState : HighlightState
{
    /// <param name="highlightFirst">Whether to start on the first item, as for one opened with the keyboard.</param>
    public MenuState(IReadOnlyList<MenuItem> items, bool highlightFirst)
    {
        if (highlightFirst) Move(items, 1);
    }

    /// <summary>Moves the highlight to the next item that can be picked, going round at the ends.</summary>
    public void Move(IReadOnlyList<MenuItem> items, int by)
    {
        Step(by, items.Count, at => items[at].Enabled);
    }
}
