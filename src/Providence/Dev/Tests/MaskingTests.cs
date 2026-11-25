using UnityEngine;
using Verse;
using Void;
using static Providence.Tests.TestFixture;
using static Void.Styles;

namespace Providence.Tests;

/// <summary>
///     Whether a node that blocks input hides the mouse from what is drawn before it, also inside a scroll view.
///     <para>
///         Unity derives <c>Event.mousePosition</c> again from the pass's own mouse whenever a clip is pushed or
///         popped (<c>GUI.BeginGroup</c>, <c>BeginScrollView</c>), so a test cannot fake the mouse by writing it. Instead
///         it takes the real mouse position of the paint pass it runs in and moves the tree so that the mouse is where
///         the case wants it, then sends the tree a mouse down (only the event type is set) and a repaint, and records
///         which draw callbacks still see the mouse.
///     </para>
/// </summary>
internal static class MaskingTests
{
    // Layout of the tree below, in tree coordinates (scroll offset s):
    //   header      y 0..20
    //   scroll view y 20..220, rows of 20 in content space, each at y 20 + 20 * i - s
    //   occIn       inside the scroll view, content (100,100)..(200,160): blocks input
    //   occOut      on the root, (300,30)..(380,110): blocks input
    private static readonly string[] Order =
        ["header", "headerAfter", .. Enumerable.Range(0, 20).Select(i => $"row{i}"), "occIn", "occOut"];

    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("masking", "blockers hide the mouse from what is drawn before them", Masking,
            NeedsPaint: true);
        yield return new TestCase("masking", "blockers work inside nested scroll views", Nested, NeedsPaint: true);
    }

    private static void Masking()
    {
        //    scroll, mouse in tree coordinates, occluder under the mouse, node that holds the mouse
        Check(0, new Vector2(50, 130), null, "row5");
        Check(0, new Vector2(150, 130), "occIn", "occIn");
        Check(0, new Vector2(330, 50), "occOut", "occOut");
        Check(60, new Vector2(150, 70), "occIn", "occIn");
        Check(60, new Vector2(150, 130), null, "row8");
        Check(0, new Vector2(50, 10), null, "header");
        Check(0, new Vector2(150, 200), null, "row9");
        Check(60, new Vector2(330, 100), "occOut", "occOut");
        // Below the scroll view's clip the content is not under the mouse.
        Check(0, new Vector2(150, 250), null, null);
    }

    /// <param name="occluder">The blocker under the mouse, which hides what is before it.</param>
    /// <param name="holder">The node whose rect holds the mouse and is not hidden.</param>
    private static void Check(float scroll, Vector2 mouse, string? occluder, string? holder)
    {
        var what = $"scroll {scroll}, mouse {mouse}";
        var e = Event.current;

        foreach (var type in new[] { EventType.MouseDown, EventType.Repaint })
        {
            // A tree of its own: a second build in the same frame is skipped unless an input event came in between.
            var seenOver = new List<string>();
            var seenType = new List<string>();
            Run(type, scroll, mouse, (id, r) =>
            {
                if (e.type == EventType.MouseDown) seenType.Add(id);
                if (e.type != EventType.Used && r.Contains(e.mousePosition)) seenOver.Add(id);
            });

            var expectedOver = holder == null ? [] : holder == "header" ? ["header", "headerAfter"] : new List<string> { holder };
            Expect(seenOver.SequenceEqual(expectedOver),
                $"{what}, {type}: the mouse is seen by [{string.Join(",", seenOver)}], expected [{string.Join(",", expectedOver)}]");

            // Only a mouse down is hidden by changing its type; everything from the blocker on still sees it. A mouse down
            // that Unity turns into Ignore (outside a clip) does not count as seen.
            if (type != EventType.MouseDown) continue;
            var first = occluder == null ? 0 : Array.IndexOf(Order, occluder);
            // Rows scrolled out of the 200 high view are not drawn at all.
            bool Drawn(string id) => !id.StartsWith("row") || int.Parse(id[3..]) is var i && i * 20 < scroll + 200 && (i + 1) * 20 > scroll;
            var expectedType = Order.Skip(first).Where(Drawn).Where(id => InClip(id, mouse)).ToList();
            Expect(seenType.SequenceEqual(expectedType),
                $"{what}, MouseDown: still unused for [{string.Join(",", seenType)}], expected [{string.Join(",", expectedType)}]");
        }

        // A vanilla button (GUI.Button, which is what Widgets.ButtonInvisible is) takes the mouse down only where nothing hides it.
        var took = new List<string>();
        Run(EventType.MouseDown, scroll, mouse, (id, r) =>
        {
            if (id == "headerAfter") return;
            var before = Event.current.type;
            Widgets.ButtonInvisible(r);
            // A button that takes the mouse down uses the event and makes itself the hot control.
            if (before != EventType.MouseDown || Event.current.type != EventType.Used) return;
            took.Add(id);
            GUIUtility.hotControl = 0;
        });
        Expect(took.SequenceEqual(holder == null ? [] : [holder]),
            $"{what}: a button takes the mouse down in [{string.Join(",", took)}], expected [{holder}]");
    }

    private static void Run(EventType type, float scroll, Vector2 mouse, Action<string, Rect> probe)
    {
        RunTree(type, mouse, probe, (b, p) => Build(b, scroll, p));
    }

    /// <summary>Draws a tree with a probe in every node, the mouse where the case wants it.</summary>
    private static void RunTree(EventType type, Vector2 mouse, Action<string, Rect> probe,
        Action<UIBranch, Action<string, Rect>> build)
    {
        var e = Event.current;
        var (savedType, real) = (e.type, e.mousePosition);

        // A tree of its own: a second build in the same frame is skipped unless an input event came in between.
        using var tree = new UITree();
        try
        {
            e.type = type;
            tree.Build(b => build(b, probe), Column().Size(400f, 300f));
            tree.Draw(new Rect(real.x - mouse.x, real.y - mouse.y, 400f, 300f));
        }
        finally
        {
            e.type = savedType;
            GUIUtility.hotControl = 0;
        }
    }

    /// <summary>
    ///     Unity turns a mouse down into Ignore inside a clip (the scroll view) that does not hold the mouse, so the nodes
    ///     in the scroll view only see it unused when the mouse is in the view.
    /// </summary>
    private static bool InClip(string id, Vector2 mouse)
    {
        var inScroll = id.StartsWith("row") || id == "occIn";
        return !inScroll || new Rect(0f, 20f, 400f, 200f).Contains(mouse);
    }

    private static void Build(UIBranch root, float scroll, Action<string, Rect> Probe)
    {

        root.Div(draw: r => Probe("header", r), style: Box().Height(20f), id: "header",
            drawAfter: r => Probe("headerAfter", r));
        root.Div(b =>
        {
            b.UpsertState<ScrollState>("scroll", () => new ScrollState()).pos = new Vector2(0f, scroll);
            for (var i = 0; i < 20; i++)
            {
                var id = $"row{i}";
                b.Div(draw: r => Probe(id, r), style: Box().Height(20f).FlexNone(), id: id);
            }

            b.Div(draw: r => Probe("occIn", r),
                style: Box().Absolute().InsetLeft(100f).InsetTop(100f).Size(100f, 60f), blocksInput: true,
                id: "occIn");
        }, style: Column().Height(200f).OverflowYScroll(), id: "scroll");
        root.Div(draw: r => Probe("occOut", r),
            style: Box().Absolute().InsetLeft(300f).InsetTop(30f).Size(80f, 80f), blocksInput: true, id: "occOut");
    }

    // Nested scroll views, in tree coordinates (outer scroll os, inner scroll is):
    //   outer view  y 0..200; its content: pre (20), inner view (content y 20..120), post (content y 120..280),
    //               occN (content (100,40)..(180,80)), which blocks input and sits over the inner view
    //   inner view  rows n0..n9 of 20 in its own content, each at screen y 20 - os + 20 * i - is
    private static void Nested()
    {
        //          os,  is, mouse,                 node that holds the mouse
        CheckNested(0, 40, new Vector2(50, 30), "n2");
        CheckNested(0, 40, new Vector2(120, 50), "occN");
        CheckNested(20, 0, new Vector2(120, 30), "occN");
        CheckNested(0, 40, new Vector2(120, 100), "n6");
        CheckNested(0, 40, new Vector2(50, 150), "post");
        CheckNested(30, 10, new Vector2(50, 70), "n4");
    }

    private static void CheckNested(float outerScroll, float innerScroll, Vector2 mouse, string holder)
    {
        var what = $"nested, outer {outerScroll}, inner {innerScroll}, mouse {mouse}";
        void Tree(UIBranch root, Action<string, Rect> probe) => BuildNested(root, outerScroll, innerScroll, probe);

        foreach (var type in new[] { EventType.MouseDown, EventType.Repaint })
        {
            var seen = new List<string>();
            RunTree(type, mouse, (id, r) =>
            {
                var e = Event.current;
                if (e.type != EventType.Used && r.Contains(e.mousePosition)) seen.Add(id);
            }, Tree);
            Expect(seen.SequenceEqual([holder]), $"{what}, {type}: the mouse is seen by [{string.Join(",", seen)}], expected [{holder}]");
        }

        var took = new List<string>();
        RunTree(EventType.MouseDown, mouse, (id, r) =>
        {
            var before = Event.current.type;
            Widgets.ButtonInvisible(r);
            if (before == EventType.MouseDown && Event.current.type == EventType.Used) took.Add(id);
            GUIUtility.hotControl = 0;
        }, Tree);
        Expect(took.SequenceEqual([holder]), $"{what}: a button takes the mouse down in [{string.Join(",", took)}], expected [{holder}]");
    }

    private static void BuildNested(UIBranch root, float outerScroll, float innerScroll, Action<string, Rect> probe)
    {
        root.Div(outer =>
        {
            outer.UpsertState<ScrollState>("scroll", () => new ScrollState()).pos = new Vector2(0f, outerScroll);
            outer.Div(draw: r => probe("pre", r), style: Box().Height(20f).FlexNone(), id: "pre");
            outer.Div(inner =>
            {
                inner.UpsertState<ScrollState>("scroll", () => new ScrollState()).pos = new Vector2(0f, innerScroll);
                for (var i = 0; i < 10; i++)
                {
                    var id = $"n{i}";
                    inner.Div(draw: r => probe(id, r), style: Box().Height(20f).FlexNone(), id: id);
                }
            }, style: Column().Height(100f).FlexNone().OverflowYScroll(), id: "inner");
            outer.Div(draw: r => probe("post", r), style: Box().Height(160f).FlexNone(), id: "post");
            outer.Div(draw: r => probe("occN", r),
                style: Box().Absolute().InsetLeft(100f).InsetTop(40f).Size(80f, 40f), blocksInput: true, id: "occN");
        }, style: Column().Height(200f).OverflowYScroll(), id: "outer");
    }
}
