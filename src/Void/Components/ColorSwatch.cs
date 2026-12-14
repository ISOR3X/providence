using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

[StaticConstructorOnStartup]
public static class ColorSwatchComponent
{
    private const float Size = 24f;

    private const int TriangleResolution = 64;

    private static readonly Style SwatchStyle = Box().Size(Size, Size).FlexNone();

    private static Texture2D? _lowerRight;

    /// <summary>
    ///     A small square showing a color, with a border so dark and light colors both stand out. With a
    ///     <paramref name="secondColor" /> the square is cut along its diagonal: <paramref name="color" /> in the upper
    ///     left, the second in the lower right.
    /// </summary>
    public static UINode ColorSwatch(this UIBranch b, Color color, Action<ClickEvent>? onClick = null,
        Style? style = null, Color? secondColor = null, string? id = null, [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        var key = UIBranch.ResolveKey(id, file, line);
        var node = b.Div(draw: r =>
        {
            Widgets.DrawLightHighlight(r);
            var inner = r.ContractedBy(GenUI.GapTiny);
            ProfilerGui.Fill(inner, color);
            if (secondColor is { } second)
                using (new GUIColor(second))
                {
                    GUI.DrawTexture(inner, _lowerRight ??= MakeLowerRightTriangle());
                }

            if (onClick == null) return;
            Widgets.DrawHighlightIfMouseover(r);
            MouseoverSounds.DoRegion(r);
        }, style: style == null ? SwatchStyle : style.Merge(SwatchStyle), id: key);

        if (onClick != null) node.OnClick(onClick);
        return node;
    }

    /// <summary>A white triangle in the lower right half of a clear square, its edge softened over a pixel.</summary>
    private static Texture2D MakeLowerRightTriangle()
    {
        var texture = new Texture2D(TriangleResolution, TriangleResolution, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[TriangleResolution * TriangleResolution];
        // Row 0 is the bottom.
        for (var y = 0; y < TriangleResolution; y++)
            for (var x = 0; x < TriangleResolution; x++)
                pixels[y * TriangleResolution + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(x - y + 0.5f));
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }
}
