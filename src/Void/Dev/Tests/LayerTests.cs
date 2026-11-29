using UnityEngine;
using Verse;
using Void.Components;
using static Void.Dev.Tests.TestAssert;
using static Void.Styles;
using static Void.Dev.Tests.TestTree;

namespace Void.Dev.Tests;

/// <summary>What cuts a node off, and what is drawn over what.</summary>
internal static class LayerTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("layers", "hidden overflow cuts off drawing and clicks, not coordinates",
            HiddenClips, NeedsPaint: true);
        yield return new TestCase("layers", "an overlay is on top and gets out of scroll views and clips",
            OverlayOnTop, NeedsPaint: true);
    }

    // A box of 100 by 40 that clips a child twice its height.
    private static void HiddenClips()
    {
        var log = new List<string>();
        using var tree = new UITree();
        var outsideOrigin = Vector2.zero;
        var insideOrigin = Vector2.zero;
        var childRect = default(Rect);

        void Build(UIBranch root)
        {
            root.Div(draw: _ => outsideOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero),
                builder: box => box.Div(draw: r =>
                {
                    insideOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);
                    childRect = r;
                }, style: Box().Size(100f, 80f).FlexNone()).OnClick(_ => log.Add("child")),
                style: Column().Size(100f, 40f).OverflowHidden());
        }

        Probe(tree, Build, new Vector2(50f, 20f));
        Expect(log.SequenceEqual(["child"]), $"a click inside the box gave [{string.Join(",", log)}]");
        Expect(insideOrigin == outsideOrigin, $"clipping moved the coordinates from {outsideOrigin} to {insideOrigin}");
        Expect(childRect.height == 80f, $"the child was drawn as {childRect}");

        log.Clear();
        Probe(tree, Build, new Vector2(50f, 60f));
        Expect(log.Count == 0, $"a click on the part cut off gave [{string.Join(",", log)}]");
    }

    // A scroll view of 100 by 40 with an overlay hanging out below it, over a clickable node.
    private static void OverlayOnTop()
    {
        var log = new List<string>();
        var order = new List<string>();
        using var tree = new UITree();
        var overlayRect = default(Rect);
        var clicked = default(ClickEvent);
        var treeAt = Vector2.zero;

        void Build(UIBranch root)
        {
            root.Div(scroll =>
            {
                scroll.Div(anchor => anchor.Div(draw: r =>
                    {
                        order.Add("overlay");
                        overlayRect = r;
                    }, style: Box().Absolute().InsetTop(20f).InsetLeft(0f).Size(100f, 60f))
                    .Overlay().OnClick(e =>
                    {
                        log.Add("overlay");
                        clicked = e;
                    }), style: Box().Size(100f, 20f).FlexNone());
            }, style: Column().Size(100f, 40f).FlexNone().OverflowYScroll());
            root.Div(draw: _ => order.Add("below"), style: Box().Size(100f, 60f).FlexNone())
                .OnClick(_ => log.Add("below")).OnHover(_ => log.Add("hover below"));
        }

        // Below the scroll view: the overlay reaches there, over the node under it.
        treeAt = Probe(tree, Build, new Vector2(50f, 60f));
        Expect(log.SequenceEqual(["overlay"]), $"a click on the overlay gave [{string.Join(",", log)}]");
        Expect(order.Count >= 2 && order[^1] == "overlay", $"drawn in the order [{string.Join(",", order)}]");
        Expect(overlayRect.position == treeAt + new Vector2(0f, 20f), $"the overlay was drawn at {overlayRect}");
        Expect(clicked.Rect == overlayRect && clicked.ScreenRect == overlayRect,
            $"the click has {clicked.Rect} and {clicked.ScreenRect}, the overlay {overlayRect}");

        // Below the overlay the node is there as before.
        log.Clear();
        Probe(tree, Build, new Vector2(50f, 90f));
        Expect(log.SequenceEqual(["below", "hover below"]) || log.SequenceEqual(["hover below", "below"]),
            $"a click beside the overlay gave [{string.Join(",", log)}]");
    }
}
