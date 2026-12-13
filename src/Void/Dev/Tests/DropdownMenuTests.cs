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
        state.Leave(1);
        Expect(state.Highlight == -1, "a row the mouse left is still highlighted");

        state.Move(items, 1);
        state.Hover(1, mouse);
        Expect(state.Highlight == 0, "a mouse at rest took the highlight back");
        state.Leave(0);
        Expect(state.Highlight == 0, "the mouse took the highlight the arrow keys gave");
    }

    private static IEnumerator Keys()
    {
        return TestTree.With(new Host(), Keys);
    }

    private static IEnumerator Keys(Host window)
    {
        var handle = window.Handle;
        Expect(window.Asked == 0, "the items of a closed menu were asked for");
        handle.Open();
        yield return 3;
        var menu = handle.Window!;

        TestTree.Press(menu, KeyCode.DownArrow);
        TestTree.Press(menu, KeyCode.RightArrow);
        yield return 3;
        var sub = Inner(menu);
        Expect(sub != null, "Right did not open the submenu");
        Expect(sub!.windowRect.xMin >= menu.windowRect.xMin + 100f || sub.windowRect.xMax <= menu.windowRect.xMax,
            $"the submenu is at {sub.windowRect}, not beside {menu.windowRect}");

        // The menu under the submenu leaves the keys to it.
        TestTree.Press(menu, KeyCode.DownArrow);
        Expect(Inner(menu) == sub, "the menu under the submenu took a key");

        TestTree.Press(sub, KeyCode.LeftArrow);
        yield return 3;
        Expect(Inner(menu) == null && handle.IsOpen, "Left did not close only the submenu");

        TestTree.Press(menu, KeyCode.RightArrow);
        yield return 3;
        sub = Inner(menu)!;
        TestTree.Press(sub, KeyCode.DownArrow);
        TestTree.PressAccept();
        yield return 3;
        Expect(window.Checked, "Enter on a checkbox did not check it");
        Expect(handle.IsOpen && Inner(menu) == sub, "a checkbox closed the menu");

        TestTree.Press(sub, KeyCode.UpArrow);
        TestTree.PressAccept();
        Expect(window.Picked == "inner", $"Enter picked {window.Picked}");
        yield return 4;
        Expect(!handle.IsOpen && !Find.WindowStack.Windows.OfType<PopoverWindow>().Any(),
            "picking in a submenu did not close the menus");
        Expect(Find.WindowStack.IsOpen(window), "Enter closed the window under the menu");
    }

    private static IEnumerator Clicks()
    {
        return TestTree.With(new Host(), Clicks);
    }

    private static IEnumerator Clicks(Host window)
    {
        var handle = window.Handle;
        handle.Open();
        yield return 3;
        var menu = handle.Window!;
        TestTree.Press(menu, KeyCode.DownArrow);
        TestTree.Press(menu, KeyCode.RightArrow);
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

    private static PopoverWindow? Inner(PopoverWindow menu)
    {
        return Find.WindowStack.Windows.OfType<PopoverWindow>().FirstOrDefault(w => w.Owner == menu && !w.Closing);
    }

    private sealed class Host() : TreeWindow(220f, 60f)
    {
        private ulong _menu;

        public int Asked;
        public bool Checked;
        public string Picked = "";

        public PopoverHandle Handle => Tree.Nodes.Get<PopoverHandle>(_menu, "popover")!;

        protected override void Build(UIBranch b)
        {
            _menu = b.DropdownMenu((t, menu) => t.Button("Menu", onClick: _ => menu.Toggle()), Items).Key;
        }

        private IReadOnlyList<MenuItem> Items()
        {
            Asked++;
            return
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
            ];
        }
    }
}
