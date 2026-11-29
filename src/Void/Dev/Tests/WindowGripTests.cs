using UnityEngine;
using static Void.Dev.Tests.TestAssert;
using Edges = Void.WindowGrip.Edges;

namespace Void.Dev.Tests;

/// <summary>Where a window is grabbed to resize it, and what dragging there makes of it.</summary>
internal static class WindowGripTests
{
    private const Edges Corner = Edges.Right | Edges.Bottom;

    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("grip", "the right and bottom edges and their corner are grabbed", Zones);
        yield return new TestCase("grip", "a drag resizes the dragged sides, within the minimum and the screen",
            Resizing);
        yield return new TestCase("grip", "a drag follows the mouse out of the window until the button is up",
            Following);
        yield return new TestCase("grip", "each cursor arrow points its own way", Arrows);
    }

    private static void Arrows()
    {
        // Pixels as (right, down) from the one that points.
        Arrow(ResizeCursor.Shape.Horizontal, new Vector2Int(8, 0), new Vector2Int(0, 8));
        Arrow(ResizeCursor.Shape.Vertical, new Vector2Int(0, 8), new Vector2Int(8, 0));
        Arrow(ResizeCursor.Shape.Diagonal, new Vector2Int(5, 5), new Vector2Int(5, -5));

        void Arrow(ResizeCursor.Shape shape, Vector2Int along, Vector2Int beside)
        {
            var pixels = ResizeCursor.Pixels(shape);

            Color32 At(Vector2Int offset)
            {
                return pixels[(ResizeCursor.Size - 1 - 16 - offset.y) * ResizeCursor.Size + 16 + offset.x];
            }

            Expect(At(Vector2Int.zero) is { a: 255, r: 255 }, $"{shape}: the middle is {At(Vector2Int.zero)}");
            Expect(At(along).a == 255 && At(Vector2Int.zero - along).a == 255, $"{shape}: no arrow at {along}");
            Expect(At(beside).a == 0, $"{shape}: something beside the arrow at {beside}");
        }
    }

    private static void Following()
    {
        var grip = new WindowGrip();
        var window = new Rect(100f, 50f, 400f, 300f);
        var screen = new Vector2(1000f, 800f);
        grip.Begin(Corner, new Vector2(498f, 348f), window.size);

        var changed = grip.Follow(window, new Vector2(598f, 398f), true, screen, out var resized);
        Expect(changed && resized == new Rect(100f, 50f, 500f, 350f), $"outside the window gave {resized}");

        changed = grip.Follow(resized, new Vector2(700f, 500f), false, screen, out var released);
        Expect(!changed && released == resized, $"releasing gave {released}");

        changed = grip.Follow(resized, new Vector2(700f, 500f), true, screen, out var after);
        Expect(!changed && after == resized, $"a press after the release gave {after}");
    }

    private static void Zones()
    {
        var size = new Vector2(400f, 300f);

        At(200f, 150f, Edges.None);
        At(2f, 2f, Edges.None);
        At(397f, 150f, Edges.Right);
        At(397f, 2f, Edges.Right);
        At(393f, 150f, Edges.None);
        At(200f, 297f, Edges.Bottom);
        At(200f, 293f, Edges.None);
        At(392f, 292f, Corner);
        At(399f, 299f, Corner);
        At(401f, 150f, Edges.None);
        At(200f, 301f, Edges.None);

        void At(float x, float y, Edges expected)
        {
            var edges = WindowGrip.EdgesAt(new Vector2(x, y), size);
            Expect(edges == expected, $"({x}, {y}) grabbed {edges}, not {expected}");
        }
    }

    private static void Resizing()
    {
        var window = new Rect(100f, 50f, 400f, 300f);
        var screen = new Vector2(1000f, 800f);

        Drag(Edges.Right, new Vector2(30.4f, 90f), new Rect(100f, 50f, 430f, 300f));
        Drag(Edges.Bottom, new Vector2(90f, -40f), new Rect(100f, 50f, 400f, 260f));
        Drag(Corner, new Vector2(20f, 10f), new Rect(100f, 50f, 420f, 310f));
        Drag(Corner, new Vector2(-900f, -900f), new Rect(100f, 50f, 150f, 150f));
        Drag(Corner, new Vector2(900f, 900f), new Rect(100f, 50f, 900f, 750f));

        void Drag(Edges edges, Vector2 delta, Rect expected)
        {
            var resized = WindowGrip.Resized(window, window.size, delta, edges, screen);
            Expect(resized == expected, $"dragging {edges} by {delta} gave {resized}, not {expected}");
        }
    }
}
