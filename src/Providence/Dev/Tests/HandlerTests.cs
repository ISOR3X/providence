using UnityEngine;
using Verse;
using Providence.Components;
using Void;
using Void.Components;
using static Providence.Tests.TestFixture;
using static Void.Styles;

namespace Providence.Tests;

/// <summary>
///     Click and hover handlers on nodes (<c>OnClick</c>, <c>OnHover</c>). Like <see cref="MaskingTests" /> these send
///     the tree events from inside a real paint pass and move the tree under the real mouse. The same tree takes the
///     press and the release, since a click is both.
/// </summary>
internal static class HandlerTests
{
    // Layout of the tree below, in tree coordinates (scroll offset s):
    //   parent  (0,0)..(400,100), clickable; child (0,0)..(100,40) inside it, clickable
    //   scroll  y 100..300, rows of 20 (content y 20 * i), each clickable; ov in its content (100,40)..(200,100),
    //           which blocks input and is clickable
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("handlers", "the topmost clickable node gets the click, on release",
            TopmostGetsClick, NeedsPaint: true);
        yield return new TestCase("handlers", "a click can go on to the next node", Bubbling, NeedsPaint: true);
        yield return new TestCase("handlers", "handlers inside scroll views and under blockers", Scrolling,
            NeedsPaint: true);
        yield return new TestCase("handlers", "hover only reaches what is not hidden", Hover, NeedsPaint: true);
        yield return new TestCase("handlers", "a control that took the press keeps the click", VanillaTakesPress,
            NeedsPaint: true);
        yield return new TestCase("handlers", "a chip clicks and shows hover through its node", ChipClicks, NeedsPaint: true);
        yield return new TestCase("handlers", "a node takes one click handler", OneClickHandler);
        yield return new TestCase("handlers", "hover handlers and tooltips stack", HandlersStack, NeedsPaint: true);
        yield return new TestCase("handlers", "tooltips are asked for only where the mouse is", Tooltips, NeedsPaint: true);
        yield return new TestCase("handlers", "a labeled checkbox toggles once, from the label or the box", LabeledCheckbox,
            NeedsPaint: true);
        yield return new TestCase("handlers", "a button clicks on release, a disabled one swallows the click", ButtonClicks,
            NeedsPaint: true);
        yield return new TestCase("handlers", "a node that takes over a pressed node's key is not clicked",
            ReusedKeyNotClicked, NeedsPaint: true);
        yield return new TestCase("state", "nodes from one call site have their own state", StatePerNode);
        yield return new TestCase("state", "collapsibles from one call site open on their own", CollapsiblesApart,
            NeedsPaint: true);
        yield return new TestCase("style", "merging keeps the edges that are not overridden", MergeKeepsEdges);
        yield return new TestCase("style", "text style is inherited until a node sets its own", TextInherits);
        yield return new TestCase("style", "styling a node changes it and not the shared style", NodeStyling,
            NeedsPaint: true);
    }

    private static void TextInherits()
    {
        using var tree = new UITree();
        UINode plain = default, own = default, outside = default, label = default;

        tree.Build(root =>
        {
            root.Div(b =>
            {
                plain = b.Text("plain");
                own = b.Text("own").Font(GameFont.Medium);
            }).Font(GameFont.Tiny).TextColor(Color.red);
            outside = root.Text("outside");
            root.Button(content: b => label = b.Text("content"), disabled: true);
        });

        Expect(plain.TextStyle is { Font: GameFont.Tiny } p && p.Color == Color.red,
            $"a child did not inherit from its parent: {plain.TextStyle}");
        Expect(own.TextStyle is { Font: GameFont.Medium } o && o.Color == Color.red,
            $"a child's own font did not replace only the font: {own.TextStyle}");
        Expect(outside.TextStyle == TextStyle.Default, $"a sibling of the parent got {outside.TextStyle}");
        Expect(label.TextStyle.Color == ComponentVariant.Soft.TextColor(ComponentColor.Primary, true),
            $"a button's content did not get its color: {label.TextStyle}");
    }

    private static void NodeStyling()
    {
        var shared = Box().Size(100f, 20f);
        var rects = new Dictionary<string, Rect>();
        using var tree = new UITree();
        var e = Event.current;
        var saved = e.type;
        try
        {
            e.type = EventType.Repaint;
            tree.Build(root =>
            {
                root.Div(draw: r => rects["wide"] = r, style: shared).Width(150f);
                root.Div(draw: r => rects["shared"] = r, style: shared);
                root.Div(draw: r => rects["bare"] = r).Height(30f).Width(40f);
                // A font set on the parent after its text was added still decides how tall that is.
                root.Div(b => b.Text("text").Paint(r => rects["tiny"] = r)).Font(GameFont.Tiny);
                root.Div(b => b.Text("text").Paint(r => rects["medium"] = r)).Font(GameFont.Medium);
            }, Column().Size(400f, 300f).ItemsStart());
            tree.Draw(new Rect(0f, 0f, 400f, 300f));
        }
        finally
        {
            e.type = saved;
        }

        Expect(rects["wide"].width == 150f && rects["wide"].height == 20f, $"the styled node is {rects["wide"]}");
        Expect(rects["shared"].width == 100f && shared.width!.Value.value == 100f,
            $"the shared style changed: {rects["shared"]}");
        Expect(rects["bare"].width == 40f && rects["bare"].height == 30f, $"the node without a style is {rects["bare"]}");
        Expect(rects["tiny"].height < rects["medium"].height,
            $"text heights {rects["tiny"].height} (tiny) and {rects["medium"].height} (medium)");
    }

    private static void ReusedKeyNotClicked()
    {
        var log = new List<string>();
        using var tree = new UITree();

        // The first node goes away between press and release, and a later one gets its key.
        var first = Step(EventType.MouseDown, "first");
        Step(EventType.MouseDrag, null);
        var second = Step(EventType.MouseUp, "second");

        Expect(first == second, $"the key was not reused ({first}, then {second}), so this tests nothing");
        Expect(log.Count == 0, $"a node that was never pressed was clicked: [{string.Join(",", log)}]");

        ulong Step(EventType type, string? id)
        {
            var key = 0UL;
            var e = Event.current;
            var (saved, real) = (e.type, e.mousePosition);
            try
            {
                e.type = type;
                tree.Build(root =>
                {
                    if (id == null) return;
                    var node = root.Div(style: Box().Size(100f, 40f), id: id).OnClick(_ => log.Add(id));
                    key = node.Key;
                }, Column().Size(400f, 300f));
                tree.Draw(new Rect(real.x - 50f, real.y - 20f, 400f, 300f));
            }
            finally
            {
                e.type = saved;
                GUIUtility.hotControl = 0;
            }

            return key;
        }
    }

    private static void StatePerNode()
    {
        using var tree = new UITree();
        var states = new List<List<int>>();
        tree.Build(root =>
        {
            for (var i = 0; i < 2; i++) states.Add(root.Div().UpsertState("list", () => new List<int>()));
        });

        Expect(!ReferenceEquals(states[0], states[1]), "two nodes from one call site share their state");
    }

    private static void CollapsiblesApart()
    {
        using var tree = new UITree();
        var built = new List<int>();

        // A click on the first header (the top of the tree), then one build more to see what is open.
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp, EventType.Repaint })
        {
            var e = Event.current;
            var (saved, real) = (e.type, e.mousePosition);
            try
            {
                e.type = type;
                built.Clear();
                tree.Build(root =>
                {
                    for (var i = 0; i < 2; i++)
                    {
                        var index = i;
                        root.Collapsible($"Section {index}", c =>
                        {
                            built.Add(index);
                            c.Div(style: Box().Height(20f));
                        });
                    }
                }, Column().Size(400f, 300f));
                tree.Draw(new Rect(real.x - 50f, real.y - 5f, 400f, 300f));
            }
            finally
            {
                e.type = saved;
                GUIUtility.hotControl = 0;
            }
        }

        Expect(built.SequenceEqual([0]), $"after opening the first, [{string.Join(",", built)}] were open, expected [0]");
    }

    private static void MergeKeepsEdges()
    {
        var merged = Box().PadTop(1f).GapX(2f).Merge(Box().Padding(5f).Gap(7f));
        var padding = merged.padding!.Value;
        var gap = merged.gap!.Value;

        Expect(padding.Top.value == 1f && padding.Left.value == 5f && padding.Right.value == 5f &&
               padding.Bottom.value == 5f,
            $"padding merged to {padding.Top.value}, {padding.Right.value}, {padding.Bottom.value}, {padding.Left.value}");
        Expect(gap.Width.value == 2f && gap.Height.value == 7f,
            $"gap merged to {gap.Width.value}, {gap.Height.value}");
    }

    private static void TopmostGetsClick()
    {
        var log = new List<string>();
        using var tree = new UITree();

        Click(tree, log, bubble: false, 0, new Vector2(50, 20), new Vector2(50, 20));
        Expect(log.SequenceEqual(["child"]), $"a click on the child went to [{string.Join(",", log)}], expected [child]");

        log.Clear();
        Click(tree, log, bubble: false, 0, new Vector2(200, 20), new Vector2(200, 20));
        Expect(log.SequenceEqual(["parent"]), $"a click on the parent went to [{string.Join(",", log)}], expected [parent]");

        // Press on the child, release on the parent: not a click on either.
        log.Clear();
        Click(tree, log, bubble: false, 0, new Vector2(50, 20), new Vector2(200, 20));
        Expect(log.Count == 0, $"a press and release on different nodes clicked [{string.Join(",", log)}]");

        // Nothing happens on the press itself.
        log.Clear();
        Send(tree, log, false, 0, EventType.MouseDown, new Vector2(50, 20));
        Expect(log.Count == 0, $"a press already clicked [{string.Join(",", log)}]");
        Send(tree, log, false, 0, EventType.MouseUp, new Vector2(50, 20));
        Expect(log.SequenceEqual(["child"]), $"the release went to [{string.Join(",", log)}], expected [child]");

        // A release with no press before it is no click.
        log.Clear();
        Send(tree, log, false, 0, EventType.MouseUp, new Vector2(50, 20));
        Expect(log.Count == 0, $"a release without a press clicked [{string.Join(",", log)}]");
    }

    private static void Bubbling()
    {
        var log = new List<string>();
        using var tree = new UITree();
        Click(tree, log, bubble: true, 0, new Vector2(50, 20), new Vector2(50, 20));
        Expect(log.SequenceEqual(["child", "parent"]), $"a bubbling click went to [{string.Join(",", log)}], expected [child,parent]");
    }

    private static void Scrolling()
    {
        var log = new List<string>();
        using var tree = new UITree();

        //     scroll, where the mouse is, what gets the click
        Check(0, new Vector2(50, 130), "row1");
        Check(0, new Vector2(150, 150), "ov");
        Check(40, new Vector2(150, 110), "ov");
        Check(40, new Vector2(50, 110), "row2");
        // Beside the blocker the row is clickable again.
        Check(0, new Vector2(250, 150), "row2");

        void Check(float scroll, Vector2 mouse, string expected)
        {
            log.Clear();
            Click(tree, log, false, scroll, mouse, mouse);
            Expect(log.SequenceEqual([expected]),
                $"scroll {scroll}, click at {mouse}: went to [{string.Join(",", log)}], expected [{expected}]");
        }
    }

    private static void Hover()
    {
        var log = new List<string>();
        using var tree = new UITree();

        //     where the mouse is, the nodes that are hovered, parents before what is inside them
        Check(0, new Vector2(50, 20), "parent,child");
        Check(0, new Vector2(200, 20), "parent");
        Check(0, new Vector2(50, 130), "row1");
        Check(0, new Vector2(150, 150), "ov");

        void Check(float scroll, Vector2 mouse, string expected)
        {
            log.Clear();
            Send(tree, log, false, scroll, EventType.Repaint, mouse);
            var hovered = string.Join(",", log.Where(l => l.StartsWith("hover ")).Select(l => l[6..]));
            Expect(hovered == expected, $"scroll {scroll}, mouse {mouse}: hovered [{hovered}], expected [{expected}]");
        }
    }

    /// <summary>
    ///     A real button inside a clickable node takes the press, so the node is not pressed and does not click when the
    ///     mouse is released.
    /// </summary>
    private static void VanillaTakesPress()
    {
        var log = new List<string>();
        using var tree = new UITree();
        var e = Event.current;
        var (saved, real) = (e.type, e.mousePosition);
        var typeAfter = EventType.Ignore;
        try
        {
            foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                e.type = type;
                tree.Build(root =>
                {
                    root.Div(inner =>
                        inner.Div(draw: r => Widgets.ButtonInvisible(r), style: Box().Size(100f, 40f), id: "vanilla"),
                        style: Box().Size(400f, 100f), id: "p").OnClick(_ => log.Add("p"));
                }, Column().Size(400f, 300f));
                tree.Draw(new Rect(real.x - 50f, real.y - 20f, 400f, 300f));
                if (type == EventType.MouseDown) typeAfter = e.type;
            }
        }
        finally
        {
            e.type = saved;
            GUIUtility.hotControl = 0;
        }

        Expect(typeAfter == EventType.Used, "the press was not taken by the button");
        Expect(log.Count == 0, $"a node clicked although a button took the press: [{string.Join(",", log)}]");
    }

    private static void ButtonClicks()
    {
        foreach (var disabled in new[] { false, true })
        {
            var log = new List<string>();
            using var tree = new UITree();
            var mouse = new Vector2(10f, 8f);
            foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                var e = Event.current;
                var (saved, real) = (e.type, e.mousePosition);
                try
                {
                    e.type = type;
                    tree.Build(root => root.Div(b => b.Button("Go", onClick: _ => log.Add("button"), disabled: disabled,
                            style: Box().Size(80f, 24f)), style: Column().Size(400f, 100f), id: "p")
                        .OnClick(_ => log.Add("parent")), Column().Size(400f, 300f));
                    tree.Draw(new Rect(real.x - mouse.x, real.y - mouse.y, 400f, 300f));
                }
                finally
                {
                    e.type = saved;
                    GUIUtility.hotControl = 0;
                }

                if (type == EventType.MouseDown)
                    Expect(log.Count == 0, $"a press already clicked [{string.Join(",", log)}]");
            }

            var expected = disabled ? "" : "button";
            Expect(string.Join(",", log) == expected,
                $"{(disabled ? "a disabled" : "an enabled")} button gave [{string.Join(",", log)}], expected [{expected}]");
        }
    }

    private static void LabeledCheckbox()
    {
        var boxX = 100f + StandardComponentSize.ButtonWidth_Default - 24f + GenUI.GapTiny + 8f;
        foreach (var (what, x) in new[] { ("label", 10f), ("box", boxX) })
        {
            var log = new List<string>();
            using var tree = new UITree();
            var mouse = new Vector2(x, 8f);
            foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp })
            {
                var e = Event.current;
                var (saved, real) = (e.type, e.mousePosition);
                try
                {
                    e.type = type;
                    tree.Build(root => root.LabeledCheckbox("Label", false, v => log.Add(v ? "on" : "off")),
                        Column().Size(400f, 300f));
                    tree.Draw(new Rect(real.x - mouse.x, real.y - mouse.y, 400f, 300f));
                }
                finally
                {
                    e.type = saved;
                    GUIUtility.hotControl = 0;
                }
            }

            Expect(log.Count == 1 && log[0] == "on", $"a click on the {what} gave [{string.Join(",", log)}], expected [on]");
        }
    }

    private static void Tooltips()
    {
        var log = new List<string>();
        using var tree = new UITree();

        // Two labeled widgets of 30 each: only what the mouse is over is asked for its tooltip.
        Check(new Vector2(10f, 10f), "first");
        Check(new Vector2(10f, 40f), "second");
        Check(new Vector2(10f, 250f), "");

        void Check(Vector2 mouse, string expected)
        {
            log.Clear();
            var e = Event.current;
            var (saved, real) = (e.type, e.mousePosition);
            try
            {
                e.type = EventType.Repaint;
                tree.Build(root =>
                {
                    foreach (var id in new[] { "first", "second" })
                        root.FormField(id, _ => { }, style: Box().Height(30f).FlexNone(), id: id).Tooltip(() =>
                        {
                            log.Add(id);
                            return null;
                        });
                }, Column().Size(400f, 300f));
                tree.Draw(new Rect(real.x - mouse.x, real.y - mouse.y, 400f, 300f));
            }
            finally
            {
                e.type = saved;
            }

            Expect(string.Join(",", log) == expected, $"mouse {mouse}: tooltips asked of [{string.Join(",", log)}], expected [{expected}]");
        }
    }

    private static void OneClickHandler()
    {
        using var tree = new UITree();
        var threw = new List<string>();

        tree.Build(root =>
        {
            Try("a div", root.Div(id: "div").OnClick(_ => { }));
            // A button has its click handler already, also when it does nothing: the caller cannot take its place.
            Try("a button", root.Button("Go", onClick: _ => { }));
            Try("a disabled button", root.Button("No", disabled: true));
        });

        Expect(threw.SequenceEqual(["a div", "a button", "a disabled button"]),
            $"a second click handler threw only on [{string.Join(",", threw)}]");

        void Try(string what, UINode node)
        {
            try
            {
                node.OnClick(_ => { });
            }
            catch (InvalidOperationException)
            {
                threw.Add(what);
            }
        }
    }

    private static void HandlersStack()
    {
        var log = new List<string>();
        using var tree = new UITree();
        var e = Event.current;
        var (saved, real) = (e.type, e.mousePosition);
        try
        {
            e.type = EventType.Repaint;
            tree.Build(root => root.Div(draw: _ => log.Add("draw"), style: Box().Size(100f, 40f))
                .Paint(_ => log.Add("paint")).Paint(_ => log.Add("under"))
                .OnHover(_ => log.Add("hover 1")).OnHover(_ => log.Add("hover 2"))
                .Tooltip(() =>
                {
                    log.Add("tip 1");
                    return null;
                })
                .Tooltip(() =>
                {
                    log.Add("tip 2");
                    return null;
                }), Column().Size(400f, 300f));
            tree.Draw(new Rect(real.x - 50f, real.y - 20f, 400f, 300f));
        }
        finally
        {
            e.type = saved;
        }

        var got = string.Join(",", log);
        Expect(got == "under,paint,draw,hover 1,hover 2,tip 1,tip 2", $"ran [{got}]");
    }

    private static void ChipClicks()
    {
        var log = new List<string>();
        using var tree = new UITree();
        var mouse = new Vector2(3f, 12f);
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp, EventType.Repaint })
        {
            var e = Event.current;
            var (saved, real) = (e.type, e.mousePosition);
            try
            {
                e.type = type;
                tree.Build(root => root.Chip("label", onClick: _ => log.Add("click"), onClose: _ => log.Add("close"))
                    .OnHover(_ => log.Add("hover")), Column().Size(400f, 300f));
                tree.Draw(new Rect(real.x - mouse.x, real.y - mouse.y, 400f, 300f));
            }
            finally
            {
                e.type = saved;
                GUIUtility.hotControl = 0;
            }
        }

        Expect(log.SequenceEqual(["click", "hover"]), $"a chip gave [{string.Join(",", log)}], expected [click,hover]");
    }

    private static void Click(UITree tree, List<string> log, bool bubble, float scroll, Vector2 down, Vector2 up)
    {
        Send(tree, log, bubble, scroll, EventType.MouseDown, down);
        Send(tree, log, bubble, scroll, EventType.MouseUp, up);
    }

    private static void Send(UITree tree, List<string> log, bool bubble, float scroll, EventType type, Vector2 mouse)
    {
        var e = Event.current;
        var (saved, real) = (e.type, e.mousePosition);
        try
        {
            e.type = type;
            tree.Build(b => Build(b, log, bubble, scroll), Column().Size(400f, 300f));
            tree.Draw(new Rect(real.x - mouse.x, real.y - mouse.y, 400f, 300f));
        }
        finally
        {
            e.type = saved;
            GUIUtility.hotControl = 0;
        }
    }

    private static void Build(UIBranch root, List<string> log, bool bubble, float scroll)
    {
        root.Div(b =>
        {
            b.Div(style: Box().Size(100f, 40f), id: "child")
                .OnClick(_ => log.Add("child"), bubble).OnHover(_ => log.Add("hover child"));
        }, style: Column().Height(100f), id: "parent").OnClick(_ => log.Add("parent"))
            .OnHover(_ => log.Add("hover parent"));

        root.Div(b =>
        {
            b.UpsertState<ScrollState>("scroll", () => new ScrollState()).pos = new Vector2(0f, scroll);
            for (var i = 0; i < 20; i++)
            {
                var id = $"row{i}";
                b.Div(style: Box().Height(20f).FlexNone(), id: id).OnClick(_ => log.Add(id))
                    .OnHover(_ => log.Add($"hover {id}"));
            }

            b.Div(style: Box().Absolute().InsetLeft(100f).InsetTop(40f).Size(100f, 60f), id: "ov").Occlude()
                .OnClick(_ => log.Add("ov")).OnHover(_ => log.Add("hover ov"));
        }, style: Column().Height(200f).OverflowYScroll(), id: "scroll");
    }
}
