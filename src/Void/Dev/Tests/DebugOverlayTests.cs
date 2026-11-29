using UnityEngine;
using Verse;
using static Void.Dev.Tests.TestAssert;
using static Void.Dev.Tests.TestTree;
using static Void.Styles;

namespace Void.Dev.Tests;

/// <summary>What debug drawing knows about the nodes.</summary>
internal static class DebugOverlayTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("debug", "the overlay finds the node at a place and describes it",
            FindsAndDescribes, NeedsPaint: true);
        yield return new TestCase("debug", "nothing is recorded with debug drawing off", OffRecordsNothing,
            NeedsPaint: true);
    }

    // A scroll view of 100 by 40 with a child twice its height, and a node below it.
    private static void Build(UIBranch root)
    {
        root.Div(scroll => scroll.Div(style: Box().Size(80f, 80f).FlexNone(), id: "tall"),
            style: Column().Size(100f, 40f).FlexNone().OverflowYScroll(), id: "view");
        root.Div(style: Box().Size(100f, 60f).FlexNone(), id: "below").OnClick(_ => { });
    }

    private static void FindsAndDescribes()
    {
        var was = VoidMod.Settings.drawDebug;
        using var tree = new UITree();
        try
        {
            VoidMod.Settings.drawDebug = true;
            var origin = Probe(tree, Build, new Vector2(50f, 20f));
            var overlay = tree.Debugging;
            Expect(overlay != null, "no overlay was made");
            if (overlay == null) return;

            // The root is node 0, so the view, its child and the node below are 1, 2 and 3.
            var inside = overlay.NodeAt(origin + new Vector2(50f, 20f));
            Expect(inside == 2, $"in the scroll view it found node {inside}");
            var under = overlay.NodeAt(origin + new Vector2(50f, 60f));
            Expect(under == 3, $"below the view, where the child is cut off, it found node {under}");

            var text = DebugOverlay.Describe(tree, 2, new Rect(0f, 0f, 80f, 80f)).StripTags();
            foreach (var part in new[] { "tall", "80 x 80", "view", "height: 80px" })
                Expect(text.Contains(part), $"the description lacks '{part}':\n{text}");
            var clickable = DebugOverlay.Describe(tree, 3, default).StripTags();
            Expect(clickable.Contains("input: Click"), "the click handler is not named");
        }
        finally
        {
            VoidMod.Settings.drawDebug = was;
        }
    }

    private static void OffRecordsNothing()
    {
        var was = VoidMod.Settings.drawDebug;
        using var tree = new UITree();
        try
        {
            VoidMod.Settings.drawDebug = false;
            Probe(tree, Build, new Vector2(50f, 20f));
            Expect(tree.Debugging == null, "an overlay was made");
        }
        finally
        {
            VoidMod.Settings.drawDebug = was;
        }
    }
}
