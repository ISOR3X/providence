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
        yield return new TestCase("scroll", "a gesture that reaches the end of a nested view stops there", EndStops,
            NeedsPaint: true);
        yield return new TestCase("scroll", "a new gesture at the end of a nested view scrolls the outer one", Chains,
            NeedsPaint: true);
        yield return new TestCase("scroll", "turning the wheel back goes to the view under the mouse", Reverses,
            NeedsPaint: true);
        yield return new TestCase("scroll", "an outer gesture is not taken by a nested view it crosses", Crosses,
            NeedsPaint: true);
        yield return new TestCase("scroll", "a gesture ends when the wheel turns back or the mouse moves", Ends);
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

    private static void Ends()
    {
        var owner = new object();
        var (down, at) = (new Vector2(0f, 1f), new Vector2(100f, 100f));
        WheelLatch.Reset();
        Expect(WheelLatch.Owner(down, at) == null, "there is an owner before any gesture");
        WheelLatch.Claim(owner, down, at);
        Expect(WheelLatch.Owner(down * 3f, at) == owner, "a faster turn lost the owner");
        Expect(WheelLatch.Owner(down, at + new Vector2(WheelLatch.MouseSlack - 1f, 0f)) == owner,
            "a small move of the mouse ended the gesture");
        Expect(WheelLatch.Owner(down, at + new Vector2(WheelLatch.MouseSlack + 1f, 0f)) == null,
            "the gesture went on after the mouse moved away");
        Expect(WheelLatch.Owner(-down, at) == null, "the gesture went on after the wheel turned back");
        WheelLatch.Reset();
        Expect(WheelLatch.Owner(down, at) == null && !WheelLatch.Active, "the gesture went on after a pause");
    }

    private static void EndStops()
    {
        using var scene = new NestedScene();
        scene.Wheel(1f);
        Expect(scene.Inner == 20f && scene.Outer == 0f, $"one notch: {scene}");
        Expect(scene.Wheel(1f), "the wheel was passed on at the end");
        Expect(scene.Inner == 20f && scene.Outer == 0f, $"past the end: {scene}");
    }

    private static void Chains()
    {
        using var scene = new NestedScene();
        scene.Wheel(1f);
        WheelLatch.Reset(); // The wheel came to rest.
        scene.Wheel(1f);
        Expect(scene.Inner == 20f && scene.Outer == ScrollView.WheelStep, $"{scene}");
    }

    private static void Reverses()
    {
        using var scene = new NestedScene();
        scene.Wheel(1f);
        WheelLatch.Reset();
        scene.Wheel(1f); // The outer view's gesture.
        scene.Wheel(-1f);
        Expect(scene.Inner == 0f && scene.Outer == ScrollView.WheelStep, $"{scene}");
    }

    private static void Crosses()
    {
        using var scene = new NestedScene();
        scene.Wheel(1f);
        WheelLatch.Reset();
        scene.Wheel(1f);
        scene.Inner = 0f; // It could move now.
        scene.Wheel(1f);
        Expect(scene.Inner == 0f && scene.Outer == 2f * ScrollView.WheelStep, $"{scene}");
    }

    /// <summary>
    ///     A view that can scroll by 20 at the top of one that can scroll much further, and the wheel turned with the
    ///     mouse on both.
    /// </summary>
    private sealed class NestedScene : IDisposable
    {
        private readonly UITree _tree = new();
        private ScrollState? _outer;
        private ScrollState? _inner;

        public NestedScene()
        {
            WheelLatch.Reset();
        }

        public float Outer => _outer?.pos.y ?? 0f;

        public float Inner
        {
            get => _inner?.pos.y ?? 0f;
            set => _inner!.pos.y = value;
        }

        public bool Wheel(float notches)
        {
            // High enough to still be on the nested view after the outer one has moved it up.
            return Send(_tree, Build, new Vector2(50f, 10f), new Vector2(0f, notches));
        }

        private void Build(UIBranch root)
        {
            root.Div(outer =>
            {
                _outer = Keep(outer);
                outer.Div(inner =>
                {
                    _inner = Keep(inner);
                    inner.Div(style: Box().Height(120f).FlexNone());
                }, style: Column().Height(100f).FlexNone().OverflowYScroll());
                outer.Div(style: Box().Height(600f).FlexNone());
            }, style: Column().Size(100f, 200f).OverflowYScroll());
        }

        public void Dispose()
        {
            _tree.Dispose();
            WheelLatch.Reset();
        }

        public override string ToString()
        {
            return $"the nested view is at {Inner}, the outer one at {Outer}";
        }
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
