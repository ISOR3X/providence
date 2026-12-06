using UnityEngine;
using Verse;

namespace Void;

/// <summary>
///     A float menu option that opens another float menu to its right, with a chevron on its own right. The menu it
///     came from stays open under it, and choosing an option in the submenu closes both (and any menus further up).
///     <para>
///         Vanilla closes a menu as soon as one of its options is clicked, which is what closes the first of two nested
///         menus; this option keeps it open the way <see cref="FloatMenuOptionToggle" /> does. Clicking the first menu
///         closes the submenu, and clicking anywhere else closes both, as the window stack already does for any menu.
///     </para>
/// </summary>
public sealed class FloatMenuOptionSubmenu : FloatMenuOption
{
    private const float ChevronWidth = 20f;

    private readonly List<FloatMenuOption> _children;

    /// <summary>The menu this option was drawn in and where it was in it, as of the last draw.</summary>
    private FloatMenu? _owner;

    private Rect _row;

    public FloatMenuOptionSubmenu(string label, List<FloatMenuOption> children)
        : base(label, null, extraPartWidth: ChevronWidth, playSelectionSound: false)
    {
        _children = children;
        extraPartRightJustified = true;
        extraPartOnGUI = r =>
        {
            using (new TextBlock(TextAnchor.MiddleRight))
                Widgets.Label(r with { width = r.width - 4f }, "›");    
            // The option itself handles the click; the chevron is only an indicator.
            return false;
        };
        action = Open;
    }

    public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu floatMenu)
    {
        (_owner, _row) = (floatMenu, rect);
        // The base returns true once chosen, which closes the menu. The submenu has to open from it, so it stays.
        base.DoGUI(rect, colonistOrdering, floatMenu);
        return false;
    }

    private void Open()
    {
        var owner = _owner;
        if (owner == null) return;

        // The rows are drawn in the menu's own coordinates, which start at the corner of its window.
        var anchor = new Rect(owner.windowRect.x + _row.x, owner.windowRect.y + _row.y, _row.width, _row.height);

        // Only one submenu of a menu is open at a time. Clicking a row raises its menu above the submenus it opened,
        // so the window stack does not take that for a click outside them and leaves them open.
        SubmenuWindow.CloseOpenedBy(owner);
        Find.WindowStack.Add(new SubmenuWindow(_children, owner, anchor));
    }

    /// <summary>A float menu that opens beside a row of another one instead of at the mouse.</summary>
    private sealed class SubmenuWindow : FloatMenu
    {
        /// <summary>
        ///     The menus that fade and close when the mouse is far from them, which it is on the way into a submenu: how
        ///     many open submenus hold each of them, and whether it faded before the first did.
        /// </summary>
        private static readonly Dictionary<FloatMenu, (int holders, bool vanishes)> Held = [];

        private readonly Rect _anchor;

        /// <summary>The menu this one opened from, then the one that menu opened from, and so on.</summary>
        private readonly List<FloatMenu> _ancestors = [];

        public SubmenuWindow(List<FloatMenuOption> options, FloatMenu parent, Rect anchor) : base(options)
        {
            _anchor = anchor;
            // The window stack closes an open window of the same type when one is added, which would close the
            // submenu a deeper one opens from.
            onlyOneOfTypeAllowed = false;
            _ancestors.Add(parent);
            if (parent is SubmenuWindow submenu) _ancestors.AddRange(submenu._ancestors);
        }

        /// <summary>Closes the submenus <paramref name="menu" /> opened, and those they opened in turn.</summary>
        internal static void CloseOpenedBy(FloatMenu menu)
        {
            foreach (var open in Find.WindowStack.Windows.OfType<SubmenuWindow>().ToList())
                if (open._ancestors.Contains(menu))
                    Find.WindowStack.TryRemove(open, false);
        }

        // A menu that is gone takes the submenus it opened with it. So does a click in it, of any kind: the window
        // stack raises a menu that is clicked, which puts it above the submenus it opened.
        public override void WindowUpdate()
        {
            base.WindowUpdate();
            var windows = Find.WindowStack.Windows;
            var self = windows.IndexOf(this);
            if (_ancestors.Any(menu =>
                {
                    var at = windows.IndexOf(menu);
                    return at < 0 || at > self;
                }))
                Find.WindowStack.TryRemove(this, false);
        }

        // Counted, so a menu is released only once none of the submenus above it is left, in whatever order they open
        // and close: clicking another row closes one submenu and opens the next.
        public override void PostOpen()
        {
            base.PostOpen();
            foreach (var menu in _ancestors)
            {
                Held[menu] = Held.TryGetValue(menu, out var held)
                    ? (held.holders + 1, held.vanishes)
                    : (1, menu.vanishIfMouseDistant);
                menu.vanishIfMouseDistant = false;
            }
        }

        public override void PostClose()
        {
            base.PostClose();
            foreach (var menu in _ancestors)
            {
                if (!Held.TryGetValue(menu, out var held)) continue;
                if (held.holders > 1)
                {
                    Held[menu] = (held.holders - 1, held.vanishes);
                    continue;
                }

                Held.Remove(menu);
                menu.vanishIfMouseDistant = held.vanishes;
            }
        }

        // Next to the row with the top lined up, or on its left side where there is no room on the right.
        public override void SetInitialSizeAndPosition()
        {
            var size = InitialSize;
            // Rows overlap by a pixel, and so does this with the row it opens from.
            var x = _anchor.xMax - 1f;
            if (x + size.x > UI.screenWidth) x = Mathf.Max(0f, _anchor.x + 1f - size.x);
            var y = Mathf.Max(0f, Mathf.Min(_anchor.y, UI.screenHeight - size.y));
            windowRect = new Rect(x, y, size.x, size.y);
        }

        public override void PreOptionChosen(FloatMenuOption opt)
        {
            // These keep the menus open, or open another one.
            if (opt.Disabled || opt is FloatMenuOptionSubmenu or FloatMenuOptionToggle) return;

            foreach (var menu in _ancestors) Find.WindowStack.TryRemove(menu);
        }
    }
}
