using System.Collections;
using UnityEngine;
using Verse;
using Void.Components;
using static Void.Dev.Tests.TestAssert;
using static Void.Styles;

namespace Void.Dev.Tests;

/// <summary>What a select menu lists and highlights, and picking from a real one.</summary>
internal static class SelectMenuTests
{
    private static readonly string[] Fruit = ["Apple", "Banana", "<color=red>Cherry</color>", "Pineapple"];

    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("select menu", "the search matches any part of a label, ignoring case", Searching);
        yield return new TestCase("select menu", "the arrows skip what cannot be picked and go round", Moving);
        yield return new TestCase("select menu", "a resting mouse does not take the highlight", Hovering);
        yield return new TestCase("select menu", "it is opened on the selected item, and picked from with the keys",
            Picking);
    }

    private static SelectMenuState<string> State(string? selected = null)
    {
        return new SelectMenuState<string>(Fruit, fruit => fruit, selected);
    }

    private static void Searching()
    {
        var state = State("Banana");
        Expect(state.Highlight == 1, $"it opens on {state.Highlight}, not on the selected item");

        state.Search("APPLE");
        Expect(state.Shown.SequenceEqual([0, 3]), $"APPLE leaves [{string.Join(",", state.Shown)}]");
        Expect(state.Highlight == 0, "the first match is not highlighted");

        state.Search("cherry");
        Expect(state.Shown.SequenceEqual([2]), "a label with rich text tags is not found by its text");
        state.Search("color");
        Expect(state.Shown.Count == 0, "the tags of a label are searched");
    }

    private static void Moving()
    {
        var state = State();
        Func<string, bool> notBanana = fruit => fruit != "Banana";

        state.Move(1, notBanana);
        Expect(state.Highlight == 2, $"down from the top is {state.Highlight}, not past the disabled item");
        state.Move(1, notBanana);
        state.Move(1, notBanana);
        Expect(state.Highlight == 0, $"down from the end is {state.Highlight}, not the top");
        state.Move(-1, notBanana);
        Expect(state.Highlight == 3, $"up from the top is {state.Highlight}, not the end");

        state.Search("nothing like this");
        state.Move(1, notBanana);
        Expect(state.Highlight == 0, "moving in an empty list moved");
    }

    private static void Hovering()
    {
        var state = State();
        state.Hover(2, new Vector2(10f, 10f));
        Expect(state.Highlight == 2, "a mouse that moved did not take the highlight");
        state.Move(1, _ => true);
        state.Hover(2, new Vector2(10f, 10f));
        Expect(state.Highlight == 3, "a mouse at rest took the highlight back");
    }

    private static IEnumerator Picking()
    {
        var window = new Host();
        try
        {
            Find.WindowStack.Add(window);
            yield return 5;
            var handle = window.Handle;

            handle.Open();
            yield return 5;
            var popover = handle.Window!;
            var state = popover.State<SelectMenuState<string>>("select")!;
            Expect(state.Highlight == 500, $"it opened on {state.Highlight}, not on the selected item");
            Expect(state.List is not null && popover.NodeCount < 150,
                $"{popover.NodeCount} nodes for 1000 items, so rows out of view are built");
            var focused = GUI.GetNameOfFocusedControl();
            Expect(focused.StartsWith("VoidInput"), $"the search box does not have the keyboard, but '{focused}'");

            Press(KeyCode.DownArrow, () => popover.DoWindowContents(default));
            Press(KeyCode.DownArrow, () => popover.DoWindowContents(default));
            Press(KeyCode.UpArrow, () => popover.DoWindowContents(default));
            Press(KeyCode.Return, () => Find.WindowStack.Notify_PressedAccept());
            Expect(window.Selected == "Item 502", $"the arrows and Enter picked {window.Selected}");
            Expect(!handle.IsOpen, "picking did not close the menu");
            Expect(Find.WindowStack.IsOpen(window), "Enter closed the window under the menu");

            yield return 3;
            handle.Open();
            yield return 3;
            handle.Window!.State<SelectMenuState<string>>("select")!.Search("item 99");
            yield return 2;
            Press(KeyCode.Return, () => Find.WindowStack.Notify_PressedAccept());
            Expect(window.Selected == "Item 99", $"Enter after a search picked {window.Selected}");
        }
        finally
        {
            Find.WindowStack.TryRemove(window, false);
        }
    }

    private static void Press(KeyCode key, Action action)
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
        private readonly List<string> _items = Enumerable.Range(1, 1000).Select(i => $"Item {i}").ToList();
        private readonly UITree _tree = new();
        private ulong _menu;

        public string Selected = "Item 501";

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
            _tree.Build(b => _menu = b.SelectMenu(_items, Selected, item => item, item => Selected = item,
                style: Box().W(180f)).Key, Column().SizeFull());
            _tree.Draw(inRect);
        }

        public override void PostClose()
        {
            base.PostClose();
            _tree.Dispose();
        }
    }
}
