using System.Collections;
using UnityEngine;
using Verse;
using Void.Components;
using static Void.Dev.Tests.TestAssert;
using static Void.Styles;

namespace Void.Dev.Tests;

/// <summary>What a dropdown menu highlights and opens, and using a real one.</summary>
internal static class DropdownMenuTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("dropdown menu", "the arrows skip what cannot be picked and go round", Moving);
        yield return new TestCase("dropdown menu", "a resting mouse does not take the highlight", Hovering);
        yield return new TestCase("dropdown menu", "submenus are opened, used and closed with the keys", Keys);
        yield return new TestCase("dropdown menu", "clicks in a submenu leave the menus under it open", Clicks);
    }

    private static void Moving()
    {
        IReadOnlyList<MenuItem> items =
        [
            MenuItem.Header("Header"), new("One", () => { }), MenuItem.Separator, new("Nothing to do"),
            new("Not now", () => { }) { DisabledReason = "no" }, MenuItem.Checkbox("Check", () => true, _ => { })
        ];
        var state = new MenuState(items, false);
        Expect(state.Highlight == -1, "one opened with the mouse starts highlighted");

        state.Move(items, -1);
        Expect(state.Highlight == 5, $"up with nothing highlighted is {state.Highlight}, not the last item");
        state.Move(items, 1);
        Expect(state.Highlight == 1, $"down from the end is {state.Highlight}, not the first item to pick");
        state.Move(items, 1);
        Expect(state.Highlight == 5, $"down is {state.Highlight}, not past what cannot be picked");

        Expect(new MenuState(items, true).Highlight == 1, "one opened with the keyboard does not start on an item");
    }

    private static void Hovering()
    {
        IReadOnlyList<MenuItem> items = [new("One", () => { }), new("Two", () => { })];
        var state = new MenuState(items, false);
        var mouse = new Vector2(10f, 10f);

        state.Hover(1, mouse);
        Expect(state.Highlight == 1, "a row the mouse moved to is not highlighted");
        state.Move(items, 1);
        state.Hover(1, mouse);
        Expect(state.Highlight == 0, "a mouse at rest took the highlight back");
    }

    private static IEnumerator Keys()
    {
        var window = new Host();
        try
        {
            Find.WindowStack.Add(window);
            yield return 5;
            var handle = window.Handle;
            handle.Open();
            yield return 3;
            var menu = handle.Window!;

            Press(menu, KeyCode.DownArrow);
            Press(menu, KeyCode.RightArrow);
            yield return 3;
            var sub = Inner(menu);
            Expect(sub != null, "Right did not open the submenu");
            Expect(sub!.windowRect.xMin >= menu.windowRect.xMin + 100f || sub.windowRect.xMax <= menu.windowRect.xMax,
                $"the submenu is at {sub.windowRect}, not beside {menu.windowRect}");

            // The menu under the submenu leaves the keys to it.
            Press(menu, KeyCode.DownArrow);
            Expect(Inner(menu) == sub, "the menu under the submenu took a key");

            Press(sub, KeyCode.LeftArrow);
            yield return 3;
            Expect(Inner(menu) == null && handle.IsOpen, "Left did not close only the submenu");

            Press(menu, KeyCode.RightArrow);
            yield return 3;
            sub = Inner(menu)!;
            Press(sub, KeyCode.DownArrow);
            Accept();
            yield return 3;
            Expect(window.Checked, "Enter on a checkbox did not check it");
            Expect(handle.IsOpen && Inner(menu) == sub, "a checkbox closed the menu");

            Press(sub, KeyCode.UpArrow);
            Accept();
            Expect(window.Picked == "inner", $"Enter picked {window.Picked}");
            yield return 4;
            Expect(!handle.IsOpen && !Find.WindowStack.Windows.OfType<PopoverWindow>().Any(),
                "picking in a submenu did not close the menus");
            Expect(Find.WindowStack.IsOpen(window), "Enter closed the window under the menu");
        }
        finally
        {
            Find.WindowStack.TryRemove(window, false);
        }
    }

    private static IEnumerator Clicks()
    {
        var window = new Host();
        try
        {
            Find.WindowStack.Add(window);
            yield return 5;
            var handle = window.Handle;
            handle.Open();
            yield return 3;
            var menu = handle.Window!;
            Press(menu, KeyCode.DownArrow);
            Press(menu, KeyCode.RightArrow);
            yield return 3;
            var sub = Inner(menu)!;

            menu.ClickedOutside(sub, sub.windowRect.center);
            Expect(!menu.Closing, "a click in the submenu closed the menu");
            // As the window stack does with a window that is clicked.
            Find.WindowStack.Notify_ClickedInsideWindow(menu);
            menu.ClickedOutside(sub, sub.windowRect.center);
            Expect(!menu.Closing, "a click in a submenu that is under its menu closed the menu");
            sub.ClickedOutside(menu, menu.windowRect.center);
            Expect(sub.Closing && !menu.Closing, "a click elsewhere in the menu did not close just the submenu");
            yield return 3;
            Expect(handle.IsOpen, "the menu closed with its submenu");
        }
        finally
        {
            Find.WindowStack.TryRemove(window, false);
        }
    }

    private static PopoverWindow? Inner(PopoverWindow menu)
    {
        return Find.WindowStack.Windows.OfType<PopoverWindow>().FirstOrDefault(w => w.Owner == menu && !w.Closing);
    }

    private static void Press(Window window, KeyCode key)
    {
        WithKey(key, window.ExtraOnGUI);
    }

    private static void Accept()
    {
        WithKey(KeyCode.Return, () => Find.WindowStack.Notify_PressedAccept());
    }

    private static void WithKey(KeyCode key, Action action)
    {
        var e = Event.current;
        var (type, code) = (e.type, e.keyCode);
        try
        {
            (e.type, e.keyCode) = (EventType.KeyDown, key);
            action();
        }
        finally
        {
            (e.type, e.keyCode) = (type, code);
        }
    }

    private sealed class Host : Window
    {
        private readonly UITree _tree = new();
        private ulong _menu;

        public bool Checked;
        public string Picked = "";

        public Host()
        {
            doWindowBackground = false;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize => new(220f, 60f);
        public override float Margin => 0f;

        public PopoverHandle Handle => _tree.Nodes.Get<PopoverHandle>(_menu, "popover")!;

        public override void DoWindowContents(Rect inRect)
        {
            _tree.Build(b => _menu = b.DropdownMenu(
                (t, menu) => t.Button("Menu", onClick: _ => menu.Toggle()),
                [
                    new MenuItem("More")
                    {
                        Children =
                        [
                            new MenuItem("Inner", () => Picked = "inner"),
                            MenuItem.Checkbox("Check", () => Checked, on => Checked = on)
                        ]
                    },
                    new MenuItem("Other", () => Picked = "other")
                ]).Key, Column().SizeFull());
            _tree.Draw(inRect);
        }

        public override void PostClose()
        {
            base.PostClose();
            _tree.Dispose();
        }
    }
}
