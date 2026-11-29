using UnityEngine;
using Providence.Components;
using Void;
using static Void.Styles;

namespace Providence.Tests;

/// <summary>Providence's own components, from inside a real paint pass like Void's handler tests.</summary>
internal static class ComponentTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("components", "a chip clicks and shows hover through its node", ChipClicks,
            NeedsPaint: true);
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
}
