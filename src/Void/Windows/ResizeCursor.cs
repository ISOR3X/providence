using UnityEngine;
using Verse;
using Object = UnityEngine.Object;

namespace Void;

/// <summary>
///     Replaces the mouse cursor with a double-headed arrow while something can be resized: call <see cref="Show" />
///     on every repaint for as long as it can. The game's cursor comes back after a frame without a call, so nothing
///     has to say when it is over, also not what is closed or no longer drawn while under the mouse.
///     <para>
///         The arrows are drawn here, as Unity has no way to ask for the system's resize cursors.
///     </para>
/// </summary>
internal static class ResizeCursor
{
    internal const int Size = 32;

    /// <summary>The pixel that points, counted from the top left. The arrows are centred on it.</summary>
    private const int Hotspot = 16;

    // Half the arrow's length, the length and half the width of its heads, and half the width of the shaft.
    private const float Reach = 10f;
    private const float HeadLength = 5.5f;
    private const float HeadWidth = 5.5f;
    private const float ShaftWidth = 1f;
    private const float Outline = 1.25f;

    /// <summary>Samples per pixel along each axis, for smooth edges.</summary>
    private const int Samples = 4;

    private static readonly Vector2[] Arrow =
    [
        new(-Reach, 0f),
        new(HeadLength - Reach, -HeadWidth),
        new(HeadLength - Reach, -ShaftWidth),
        new(Reach - HeadLength, -ShaftWidth),
        new(Reach - HeadLength, -HeadWidth),
        new(Reach, 0f),
        new(Reach - HeadLength, HeadWidth),
        new(Reach - HeadLength, ShaftWidth),
        new(HeadLength - Reach, ShaftWidth),
        new(HeadLength - Reach, HeadWidth)
    ];

    private static readonly Dictionary<Shape, Texture2D> Textures = new();

    private static Updater? _updater;

    /// <summary>What was asked for since the last update. The last to ask wins.</summary>
    private static Shape? _wanted;

    private static Shape? _shown;

    /// <summary>Asks for the arrow, from the next frame on.</summary>
    public static void Show(Shape shape)
    {
        _wanted = shape;
        if (_updater != null) return;

        var host = new GameObject("Void resize cursor");
        Object.DontDestroyOnLoad(host);
        _updater = host.AddComponent<Updater>();
    }

    /// <summary>Once a frame: changes the cursor if what is asked for did.</summary>
    private static void Apply()
    {
        var wanted = _wanted;
        _wanted = null;
        if (wanted == _shown) return;

        _shown = wanted;
        if (wanted is { } shape)
        {
            if (!Textures.TryGetValue(shape, out var texture)) Textures[shape] = texture = CreateTexture(shape);
            Cursor.SetCursor(texture, new Vector2(Hotspot, Hotspot), CursorMode.Auto);
        }
        // Whichever of the two cursors the player has chosen.
        else if (Prefs.CustomCursorEnabled)
        {
            CustomCursor.Activate();
        }
        else
        {
            CustomCursor.Deactivate();
        }
    }

    /// <summary>
    ///     The arrow of a <paramref name="shape" />, white with a black outline. Rows go from the bottom up, as in a
    ///     texture.
    /// </summary>
    internal static Color32[] Pixels(Shape shape)
    {
        var along = shape switch
        {
            Shape.Horizontal => Vector2.right,
            Shape.Vertical => Vector2.up,
            _ => Vector2.one.normalized
        };
        var across = new Vector2(-along.y, along.x);
        var pixels = new Color32[Size * Size];

        for (var row = 0; row < Size; row++)
        for (var column = 0; column < Size; column++)
        {
            var covered = 0;
            var filled = 0;
            for (var sy = 0; sy < Samples; sy++)
            for (var sx = 0; sx < Samples; sx++)
            {
                // From the middle of the hotspot's pixel, with y going down the screen.
                var at = new Vector2(column - Hotspot + (sx + 0.5f) / Samples - 0.5f,
                    row - Hotspot + (sy + 0.5f) / Samples - 0.5f);
                var distance = DistanceToArrow(new Vector2(Vector2.Dot(at, along), Vector2.Dot(at, across)));
                if (distance <= Outline) covered++;
                if (distance <= 0f) filled++;
            }

            if (covered == 0) continue;

            var white = (byte)(255 * filled / covered);
            var alpha = (byte)(255 * covered / (Samples * Samples));
            pixels[(Size - 1 - row) * Size + column] = new Color32(white, white, white, alpha);
        }

        return pixels;
    }

    /// <summary>How far outside the horizontal arrow <paramref name="point" /> is; zero or less inside it.</summary>
    private static float DistanceToArrow(Vector2 point)
    {
        var inside = false;
        var nearest = float.MaxValue;
        for (int i = 0, j = Arrow.Length - 1; i < Arrow.Length; j = i++)
        {
            var a = Arrow[j];
            var edge = Arrow[i] - a;
            var t = Mathf.Clamp01(Vector2.Dot(point - a, edge) / edge.sqrMagnitude);
            nearest = Mathf.Min(nearest, (point - (a + edge * t)).magnitude);

            // Even-odd rule: count the edges crossed going right from the point.
            if (Arrow[i].y > point.y != a.y > point.y &&
                point.x < a.x + edge.x * (point.y - a.y) / edge.y)
                inside = !inside;
        }

        return inside ? -nearest : nearest;
    }

    private static Texture2D CreateTexture(Shape shape)
    {
        // Without mipmaps, readable and in this format, as a cursor has to be.
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        texture.SetPixels32(Pixels(shape));
        texture.Apply();
        return texture;
    }

    /// <summary>The way the arrow points. Diagonal is from the top left to the bottom right.</summary>
    internal enum Shape
    {
        Horizontal,
        Vertical,
        Diagonal
    }

    private sealed class Updater : MonoBehaviour
    {
        private void Update()
        {
            Apply();
        }
    }
}