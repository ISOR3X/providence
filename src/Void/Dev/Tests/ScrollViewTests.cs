using UnityEngine;
using Verse;
using static Void.Dev.Tests.TestAssert;
using static Void.Styles;
using Axis = Void.ScrollView.Axis;

namespace Void.Dev.Tests;

/// <summary>The thumbs and the wheel of Void's scroll views.</summary>
internal static class ScrollViewTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("scroll", "a thumb shows how far the view is scrolled, and drags it", Thumbs);
        yield return new TestCase("scroll", "content gets the full width, and the wheel scrolls it", Wheel,
            NeedsPaint: true);
        yield return new TestCase("scroll", "a nested view at its end leaves the wheel to the outer one", Nested,
            NeedsPaint: true);
        yield return new TestCase("scroll", "a press on the thumb does not reach the content", ThumbPress,
            NeedsPaint: true);
        yield return new TestCase("scroll", "the mouse on a thumb is hidden from the content", ThumbHover,
            NeedsPaint: true);
    }

    private static void ThumbHover()
    {
        var hovered = false;
        var over = false;
        using var tree = new UITree();

        void Build(UIBranch root)
        {
            root.Div(scroll => scroll.Div(draw: _ => over = Widgets.mouseOverScrollViewStack.Peek(),
                    style: Box().Height(300f).FlexNone()).OnHover(_ => hovered = true),
                style: Column().Size(100f, 100f).OverflowYScroll());
        }

        TestTree.Probe(tree, Build, new Vector2(95f, 10f));
        Expect(!hovered, "a node under the thumb is hovered");
        Expect(!over, "Mouse.IsOver reaches what is under the thumb");
        TestTree.Probe(tree, Build, new Vector2(50f, 10f));
        Expect(hovered && over, $"beside the thumb: hover {hovered}, Mouse.IsOver {over}");
    }

    private static void Thumbs()
    {
        var view = new Rect(10f, 20f, 100f, 104f);
        var max = new Vector2(0f, 312f);

        var top = ScrollView.Thumb(view, max, Vector2.zero, Axis.Y);
        Expect(top == new Rect(102f, 20f, 6f, 26f), $"at the top the thumb is {top}");
        var bottom = ScrollView.Thumb(view, max, max, Axis.Y);
        Expect(bottom.yMax == view.yMax, $"at the bottom the thumb is {bottom}");
        Expect(ScrollView.Thumb(view, max, max, Axis.X) == default, "there is a thumb for an axis that cannot scroll");

        // The thumb has 78 to move in, for 312 of scrolling.
        var half = ScrollView.Dragged(view, max, Vector2.zero, new Vector2(50f, 39f), Axis.Y);
        Expect(half == new Vector2(0f, 156f), $"half the way gave {half}");
        var past = ScrollView.Dragged(view, max, half, new Vector2(0f, 500f), Axis.Y);
        Expect(past == max, $"dragging past the end gave {past}");
    }

    private static void Wheel()
    {
        using var tree = new UITree();
        var row = default(Rect);

        var state = default(ScrollState);

        void Build(UIBranch root)
        {
            root.Div(scroll =>
            {
                state = Keep(scroll);
                scroll.Div(draw: r => row = r, style: Box().Height(300f).FlexNone());
            }, style: Column().Size(100f, 100f).OverflowYScroll());
        }

        var used = Send(tree, Build, new Vector2(50f, 50f), new Vector2(0f, 1f));
        Expect(used, "the wheel was not taken");
        Expect(state?.pos == new Vector2(0f, ScrollView.WheelStep), $"one notch scrolled to {state?.pos}");
        Expect(row.width == 100f, $"the content is {row.width} wide in a view of 100");
        Expect(Widgets.mouseOverScrollViewStack.Count == 0, "a scroll view was left on the stack");
    }

    private static void Nested()
    {
        using var tree = new UITree();
        var state = default(ScrollState);

        void Build(UIBranch root)
        {
            root.Div(outer =>
            {
                state = Keep(outer);
                // Content that fits: it cannot move.
                outer.Div(inner => inner.Div(style: Box().Height(20f).FlexNone()),
                    style: Column().Height(50f).FlexNone().OverflowYScroll());
                outer.Div(style: Box().Height(300f).FlexNone());
            }, style: Column().Size(100f, 100f).OverflowYScroll());
        }

        // As if no outer view was just scrolled, which would hold the wheel back from the inner one anyway.
        WheelLatch.Reset();
        Send(tree, Build, new Vector2(50f, 25f), new Vector2(0f, 1f));
        Expect(state?.pos.y == ScrollView.WheelStep, $"the outer view is at {state?.pos}");
        WheelLatch.Reset();
    }

    private static void ThumbPress()
    {
        var clicks = 0;
        using var tree = new UITree();

        void Build(UIBranch root)
        {
            root.Div(scroll => scroll.Div(style: Box().Height(300f).FlexNone()).OnClick(_ => clicks++),
                style: Column().Size(100f, 100f).OverflowYScroll());
        }

        TestTree.Probe(tree, Build, new Vector2(93f, 10f));
        Expect(clicks == 0, "a click on the thumb reached the content");
        TestTree.Probe(tree, Build, new Vector2(50f, 10f));
        Expect(clicks == 1, $"a click beside the thumb gave {clicks} clicks");
    }

    // The scroll state of the view being built, to look at after it is drawn.
    private static ScrollState Keep(UIBranch view)
    {
        return view.UpsertState("scroll", () => new ScrollState());
    }

    // A turn of the wheel with the real mouse at a place in the tree, and whether it was used.
    private static bool Send(UITree tree, Action<UIBranch> build, Vector2 at, Vector2 delta)
    {
        var e = Event.current;
        var (type, wheel) = (e.type, e.delta);
        var origin = e.mousePosition - at;
        try
        {
            e.type = EventType.ScrollWheel;
            e.delta = delta;
            tree.Build(build, Column().Size(400f, 300f).ItemsStart());
            tree.Draw(new Rect(origin.x, origin.y, 400f, 300f));
            return e.type == EventType.Used;
        }
        finally
        {
            e.type = type;
            e.delta = wheel;
        }
    }
}
