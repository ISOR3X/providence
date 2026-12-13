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
            static () => { }) { Steps = () => Tracking(1f) };
        yield return new TestCase("popover", "it follows its trigger at another UI scale",
            static () => { }) { Steps = () => Tracking(1.5f) };
        yield return new TestCase("popover", "it takes the keyboard, and closes on Esc and clicks elsewhere",
            static () => { }) { Steps = Closing };
        yield return new TestCase("popover", "content taller than the room scrolls inside it",
            static () => { }) { Steps = LongContent };
        yield return new TestCase("popover", "a popover in a popover is on top of it and closes with it",
            static () => { }) { Steps = Nesting };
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
            var rect = PopoverPlacement.Place(at, size, Screen, side, align);
            Expect(rect.position == expected, $"{what}: placed at {rect.position}, not {expected}");
        }
    }

    private static IEnumerator Tracking(float scale)
    {
        var saved = Prefs.UIScale;
        var window = new Host();
        try
        {
            Prefs.UIScale = scale;
            Find.WindowStack.Add(window);
            for (var i = 0; i < 5; i++) yield return null;

            var handle = window.Handle!;
            handle.Open();
            for (var i = 0; i < 3; i++) yield return null;
            Expect(handle.IsOpen, "it did not stay open");
            Placed("opened", 10f);

            window.ScrollTo(6f);
            for (var i = 0; i < 3; i++) yield return null;
            Placed("after scrolling", 4f);

            window.windowRect.x += 50f;
            for (var i = 0; i < 3; i++) yield return null;
            Placed("after moving the window", 4f);

            window.ScrollTo(80f);
            for (var i = 0; i < 4; i++) yield return null;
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
            Find.WindowStack.TryRemove(window, false);
        }
    }

    private static IEnumerator Closing()
    {
        var window = new Host();
        try
        {
            Find.WindowStack.Add(window);
            for (var i = 0; i < 5; i++) yield return null;
            var handle = window.Handle!;

            handle.Open();
            for (var i = 0; i < 5; i++) yield return null;
            var focused = GUI.GetNameOfFocusedControl();
            Expect(focused.StartsWith("VoidInput"), $"the text field does not have the keyboard, but '{focused}'");

            var popover = handle.Window!;
            popover.ClickedOutside(window, handle.Anchor.center);
            Expect(!popover.Closing, "a click on the trigger closed it, so the trigger would open it again");

            As(EventType.KeyDown, () => Find.WindowStack.Notify_PressedAccept());
            Expect(handle.IsOpen && Find.WindowStack.IsOpen(window), "Enter closed a window");

            As(EventType.KeyDown, () => Find.WindowStack.Notify_PressedCancel());
            Expect(!handle.IsOpen, "Esc did not close it");
            Expect(Find.WindowStack.IsOpen(window), "Esc closed the window under it too");

            handle.Open();
            for (var i = 0; i < 3; i++) yield return null;
            handle.Window!.ClickedOutside(window, handle.Anchor.center + new Vector2(0f, 200f));
            yield return null;
            yield return null;
            Expect(!handle.IsOpen, "a click elsewhere in the window did not close it");
            Expect(handle.Window == null, "the trigger still holds on to the closed window");

            // The whole way through the window stack, which cannot lose a window while it tells them of a click.
            handle.Open();
            for (var i = 0; i < 3; i++) yield return null;
            Find.WindowStack.Notify_ClickedInsideWindow(window);
            yield return null;
            yield return null;
        }
        finally
        {
            Find.WindowStack.TryRemove(window, false);
        }
    }

    private static IEnumerator LongContent()
    {
        var window = new Host { ContentHeight = 5000f };
        try
        {
            Find.WindowStack.Add(window);
            for (var i = 0; i < 5; i++) yield return null;
            var handle = window.Handle!;

            handle.Open();
            for (var i = 0; i < 3; i++) yield return null;
            var rect = handle.Window!.windowRect;
            var room = PopoverPlacement.MaxHeight(handle.Anchor, new Vector2(UI.screenWidth, UI.screenHeight),
                PopoverSide.Bottom);
            Expect(rect.height > 0f && rect.height <= room, $"it is {rect.height} high in a room of {room}");
            Expect(!rect.Overlaps(handle.Anchor), $"it covers its trigger: {rect} over {handle.Anchor}");
        }
        finally
        {
            Find.WindowStack.TryRemove(window, false);
        }
    }

    private static IEnumerator Nesting()
    {
        var window = new Host();
        try
        {
            Find.WindowStack.Add(window);
            for (var i = 0; i < 5; i++) yield return null;
            var parent = window.Handle!;

            parent.Open();
            for (var i = 0; i < 3; i++) yield return null;
            var child = window.Child!;
            child.Open();
            for (var i = 0; i < 3; i++) yield return null;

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
            for (var i = 0; i < 3; i++) yield return null;
            parent.Close();
            for (var i = 0; i < 4; i++) yield return null;
            Expect(!child.IsOpen, "the inner one stayed open without the outer one");
        }
        finally
        {
            Find.WindowStack.TryRemove(window, false);
        }
    }

    private static void As(EventType type, Action action)
    {
        var saved = Event.current.type;
        try
        {
            Event.current.type = type;
            action();
        }
        finally
        {
            Event.current.type = saved;
        }
    }

    // A popover 10 down a scroll view of 200 by 60, with a text field and a popover of its own.
    private sealed class Host : Window
    {
        private readonly UITree _tree = new();
        private ulong _view;

        public PopoverHandle? Handle;
        public PopoverHandle? Child;

        /// <summary>The height of an extra block in the popover.</summary>
        public float ContentHeight;

        public Host()
        {
            doWindowBackground = false;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize => new(200f, 60f);
        public override float Margin => 0f;

        public void ScrollTo(float y)
        {
            _tree.Nodes.Get<ScrollState>(_view, "scroll")!.pos.y = y;
        }

        public override void DoWindowContents(Rect inRect)
        {
            _tree.Build(b =>
            {
                _view = b.Div(view =>
                {
                    view.Div().H(10f).FlexNone();
                    view.Popover((t, popover) =>
                    {
                        Handle = popover;
                        t.Div().Size(80f, 20f);
                    }, (p, _) =>
                    {
                        p.Input("text", _ => { }, autoFocus: true);
                        p.Div().H(ContentHeight).FlexNone();
                        p.Popover((t, popover) =>
                        {
                            Child = popover;
                            t.Div().Size(80f, 20f);
                        }, (inner, _) => inner.Text("inner"), PopoverSide.Right);
                    });
                    view.Div().H(200f).FlexNone();
                }, style: Column().Size(200f, 60f).OverflowYScroll()).Key;
            }, Column().SizeFull());
            _tree.Draw(inRect);
        }

        public override void PostClose()
        {
            base.PostClose();
            _tree.Dispose();
        }
    }
}
