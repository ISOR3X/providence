using UnityEngine;
using Verse;
using Void.Components;
using Void.Native;
using static Void.Dev.Tests.TestAssert;
using static Void.Styles;
using static Void.Dev.Tests.TestTree;

namespace Void.Dev.Tests;

/// <summary>Merging, inheriting and changing styles, and what the tree paints from them.</summary>
internal static class StyleTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("style", "a cached style cannot be changed, and lengths are whole pixels",
            FrozenAndWhole);
        yield return new TestCase("style", "text, icons and backgrounds are painted by the tree",
            PaintsContent, NeedsPaint: true);
        yield return new TestCase("style", "merging keeps the edges that are not overridden",
            MergeKeepsEdges);
        yield return new TestCase("style", "text style is inherited until a node sets its own",
            TextInherits);
        yield return new TestCase("style", "styling a node changes it and not the shared style",
            NodeStyling, NeedsPaint: true);
    }

    private static void FrozenAndWhole()
    {
        var cache = new StyleCache<int>(width => Box().Width(width));
        var style = cache.Get(10);
        var threw = false;
        try
        {
            style.Width(20f);
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }

        Expect(threw && style.width!.Value.value == 10f, "a cached style was changed");
        Expect(style.Merge(Box()).Width(20f).width!.Value.value == 20f, "a merged copy could not be changed");

        var rounded = Box().Width(10.4f).PadTop(2.6f);
        Expect(rounded.width!.Value.value == 10f && rounded.padding!.Value.Top.value == 3f,
            $"lengths became {rounded.width!.Value.value} and {rounded.padding!.Value.Top.value}");
        Expect(Box().Width(Dimension.Percent(0.5f)).width!.Value.value == 0.5f, "a percentage was rounded");
    }

    // There is nothing to read back from the screen, so this checks that painting every kind runs, in a scroll view and
    // an overlay too, without an error.
    private static void PaintsContent()
    {
        using var tree = new UITree();
        Probe(tree, root => root.Div(scroll =>
        {
            scroll.Text("wrapped text");
            scroll.Text("truncated text that is far too long for the box").NoWrap().Width(40f);
            scroll.Icon(TexButton.Delete, Color.red);
            scroll.Div().Background(Color.blue).Size(20f, 20f);
            scroll.Div(o => o.Text("over")).Overlay().Absolute().InsetTop(0f);
        }, style: Column().Size(200f, 60f).OverflowYScroll()), new Vector2(5f, 5f));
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
        Expect(label.TextStyle.Color == ComponentVariant.Soft.Surface(ComponentColor.Primary, true).Text,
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
}
