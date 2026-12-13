using System.Collections;
using UnityEngine;
using Verse;
using Void.Components;
using static Void.Dev.Tests.TestAssert;
using static Void.Styles;

namespace Void.Dev.Tests;

/// <summary>Where a popover goes, and what a real one does over the frames it is open.</summary>
internal static class PopoverTests
{
    private static readonly Vector2 Screen = new(1000f, 800f);

    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("popover", "it goes to its side of the anchor, flips, and stays on screen",
            Placement);
        yield return new TestCase("popover", "it follows its trigger and closes once that is out of sight",
            () => WithHost((window, handle) => Tracking(window, handle, 1f)));
        yield return new TestCase("popover", "it follows its trigger at another UI scale",
            () => WithHost((window, handle) => Tracking(window, handle, 1.5f)));
        yield return new TestCase("popover", "it takes the keyboard, and closes on Esc and clicks elsewhere",
            () => WithHost(Closing));
        yield return new TestCase("popover", "what a window lies over is not hovered", Covered);
        yield return new TestCase("popover", "content taller than the room scrolls inside it",
            () => WithHost(LongContent, 5000f));
        yield return new TestCase("popover", "a popover in a popover is on top of it and closes with it",
            () => WithHost(Nesting));
    }

    /// <summary>Runs steps with a <see cref="Host" /> on the window stack that has drawn its trigger.</summary>
    private static IEnumerator WithHost(Func<Host, PopoverHandle, IEnumerator> body, float contentHeight = 0f)
    {
        return TestTree.With(new Host { ContentHeight = contentHeight }, window => body(window, window.Handle!));
    }

    private static void Placement()
    {
        var anchor = new Rect(100f, 100f, 80f, 30f);
        var size = new Vector2(200f, 150f);

        Check(anchor, PopoverSide.Bottom, PopoverAlign.Start, new Vector2(100f, 134f), "below");
        Check(anchor, PopoverSide.Bottom, PopoverAlign.Center, new Vector2(40f, 134f), "below, centered");
        Check(anchor, PopoverSide.Right, PopoverAlign.Start, new Vector2(184f, 100f), "to the right");
        // No room above, and more below.
        Check(anchor, PopoverSide.Top, PopoverAlign.Start, new Vector2(100f, 134f), "flipped down");
        // Lined up with the right edge would leave the screen, so it is moved back onto it.
        Check(anchor, PopoverSide.Bottom, PopoverAlign.End, new Vector2(0f, 134f), "kept on screen");

        var low = new Rect(100f, 700f, 80f, 30f);
        Check(low, PopoverSide.Bottom, PopoverAlign.Start, new Vector2(100f, 546f), "flipped up");

        var most = PopoverPlacement.MaxHeight(low, Screen, PopoverSide.Bottom);
        Expect(most == 696f, $"near the bottom it may be {most} high, not the room above, 696");

        void Check(Rect at, PopoverSide side, PopoverAlign align, Vector2 expected, string what)
        {
            var taken = side;
            var rect = PopoverPlacement.Place(at, size, Screen, ref taken, align);
            Expect(rect.position == expected, $"{what}: placed at {rect.position}, not {expected}");
            Expect(taken == side || what.StartsWith("flipped"), $"{what}: said to have taken {taken}, not {side}");
        }
    }

    private static IEnumerator Tracking(Host window, PopoverHandle handle, float scale)
    {
        var saved = Prefs.UIScale;
        try
        {
            Prefs.UIScale = scale;
            yield return 5;

            handle.Open();
            yield return 3;
            Expect(handle.IsOpen, "it did not stay open");
            Placed("opened", 10f);

            window.ScrollTo(6f);
            yield return 3;
            Placed("after scrolling", 4f);

            window.windowRect.x += 50f;
            yield return 3;
            Placed("after moving the window", 4f);

            window.ScrollTo(80f);
            yield return 4;
            Expect(!handle.IsOpen, "still open with its trigger scrolled out of sight");

            void Placed(string when, float below)
            {
                var expected = window.windowRect.position + new Vector2(0f, below);
                Expect((handle.Anchor.position - expected).magnitude < 1.5f,
                    $"{when}: the trigger is taken to be at {handle.Anchor.position}, not {expected}");
                if (handle.Window is not { } popover) return;

                var at = new Vector2(handle.Anchor.x, handle.Anchor.yMax + PopoverPlacement.Offset);
                Expect((popover.windowRect.position - at).magnitude < 1.5f && popover.windowRect.height > 0f,
                    $"{when}: the popover is at {popover.windowRect}, not at {at}");
            }
        }
        finally
        {
            Prefs.UIScale = saved;
        }
    }

    private static IEnumerator Closing(Host window, PopoverHandle handle)
    {
        handle.Open();
        yield return 5;
        var focused = GUI.GetNameOfFocusedControl();
        Expect(focused.StartsWith("VoidInput"), $"the text field does not have the keyboard, but '{focused}'");

        var popover = handle.Window!;
        popover.ClickedOutside(window, handle.Anchor.center);
        Expect(!popover.Closing, "a click on the trigger closed it, so the trigger would open it again");

        TestTree.PressAccept();
        Expect(handle.IsOpen && Find.WindowStack.IsOpen(window), "Enter closed a window");

        TestTree.As(EventType.KeyDown, () => Find.WindowStack.Notify_PressedCancel());
        Expect(!handle.IsOpen, "Esc did not close it");
        Expect(Find.WindowStack.IsOpen(window), "Esc closed the window under it too");

        handle.Open();
        yield return 3;
        handle.Window!.ClickedOutside(window, handle.Anchor.center + new Vector2(0f, 200f));
        yield return 2;
        Expect(!handle.IsOpen, "a click elsewhere in the window did not close it");
        Expect(handle.Window == null, "the trigger still holds on to the closed window");

        // The whole way through the window stack, which cannot lose a window while it tells them of a click.
        handle.Open();
        yield return 3;
        Find.WindowStack.Notify_ClickedInsideWindow(window);
        yield return 2;
    }

    private static IEnumerator Covered()
    {
        return TestTree.With(new Hovered(), Covered);
    }

    // As with a menu over the fields of a section.
    private static IEnumerator Covered(Hovered window)
    {
        Expect(window.Hovers > 0, "the node under the mouse is not hovered");

        var cover = new Hovered();
        try
        {
            Find.WindowStack.Add(cover);
            yield return 3;
            var before = window.Hovers;
            yield return 3;
            Expect(window.Hovers == before, "a node under another window is still hovered");
            Expect(cover.Hovers > 0, "the node of the window on top is not hovered");
        }
        finally
        {
            Find.WindowStack.TryRemove(cover, false);
        }
    }

    // A window around the mouse, filled by a node that counts how often it is hovered.
    private sealed class Hovered : TreeWindow
    {
        public int Hovers;

        public Hovered() : base(100f, 100f)
        {
            onlyOneOfTypeAllowed = false;
        }

        public override void SetInitialSizeAndPosition()
        {
            windowRect = new Rect(UI.MousePositionOnUIInverted - new Vector2(50f, 50f), InitialSize);
        }

        protected override void Build(UIBranch b)
        {
            b.Div().Size(100f, 100f).OnHover(_ => Hovers++);
        }
    }

    private static IEnumerator LongContent(Host window, PopoverHandle handle)
    {
        handle.Open();
        yield return 3;
        var rect = handle.Window!.windowRect;
        var room = PopoverPlacement.MaxHeight(handle.Anchor, new Vector2(UI.screenWidth, UI.screenHeight),
            PopoverSide.Bottom);
        Expect(rect.height > 0f && rect.height <= room, $"it is {rect.height} high in a room of {room}");
        Expect(!rect.Overlaps(handle.Anchor), $"it covers its trigger: {rect} over {handle.Anchor}");
    }

    private static IEnumerator Nesting(Host window, PopoverHandle parent)
    {
        parent.Open();
        yield return 3;
        var child = window.Child!;
        child.Open();
        yield return 3;

        Expect(parent.IsOpen && child.IsOpen, "both are not open");
        var windows = Find.WindowStack.Windows;
        Expect(windows.IndexOf(child.Window!) > windows.IndexOf(parent.Window!), "the inner one is not on top");

        var elsewhere = new Vector2(5f, 5f);
        parent.Window!.ClickedOutside(child.Window, elsewhere);
        Expect(!parent.Window.Closing, "a click in the inner one closed the outer one");
        child.Window!.ClickedOutside(parent.Window, elsewhere);
        Expect(child.Window.Closing, "a click in the outer one left the inner one open");
        yield return null;

        child.Open();
        yield return 3;
        parent.Close();
        yield return 4;
        Expect(!child.IsOpen, "the inner one stayed open without the outer one");

        parent.Open();
        yield return 3;
        child = window.Child!;
        child.Open();
        yield return 3;
        child.CloseAll();
        yield return 4;
        Expect(!parent.IsOpen && !child.IsOpen, "closing all from the inner one left a popover open");
    }

    // A popover 10 down a scroll view of 200 by 60, with a text field and a popover of its own.
    private sealed class Host() : TreeWindow(200f, 60f)
    {
        private ulong _view;

        public PopoverHandle? Handle;
        public PopoverHandle? Child;

        /// <summary>The height of an extra block in the popover.</summary>
        public float ContentHeight;

        public void ScrollTo(float y)
        {
            Tree.Nodes.Get<ScrollState>(_view, "scroll")!.pos.y = y;
        }

        protected override void Build(UIBranch b)
        {
            _view = b.Div(view =>
            {
                view.Div().H(10f).FlexNone();
                view.Popover((t, popover) =>
                {
                    Handle = popover;
                    return t.Div().Size(80f, 20f);
                }, (p, _) =>
                {
                    p.Input("text", _ => { }, autoFocus: true);
                    p.Div().H(ContentHeight).FlexNone();
                    p.Popover((t, popover) =>
                    {
                        Child = popover;
                        return t.Div().Size(80f, 20f);
                    }, (inner, _) => inner.Text("inner"), PopoverSide.Right);
                });
                view.Div().H(200f).FlexNone();
            }, style: Column().Size(200f, 60f).OverflowYScroll()).Key;
        }
    }
}
