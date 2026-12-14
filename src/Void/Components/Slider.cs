using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using static Void.Styles;

namespace Void.Components;

[StaticConstructorOnStartup]
public static class SliderComponent
{
    // Cached base styles; they are shared, so they must not be modified.
    private static readonly StyleCache<ComponentSize> SliderStyles = new(size => Box().W(150f)
        .H(SliderHeight(size)).FlexNone());

    // Vanilla keeps these private, and Widgets.HorizontalSlider overwrites GUI.color itself, so a tint set around it
    // has no effect. A disabled slider is drawn here instead, with the same layout as vanilla.
    private static Texture2D? _sliderRail;
    private static Texture2D? _sliderHandle;

    private static float SliderHeight(ComponentSize size)
    {
        return size switch
        {
            ComponentSize.Small => 20f,
            ComponentSize.Default => 24f,
            ComponentSize.Large => 28f,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }

    /// <summary>
    ///     Adds a horizontal slider leaf for a whole number between <paramref name="min" /> and
    ///     <paramref name="max" />, moving in steps of <paramref name="step" />. The value passed in is the source of
    ///     truth every frame; <paramref name="onChange" /> fires from the draw callback with the new value when it is
    ///     dragged, as with <c>Input</c>.
    ///     <code>
    /// row.Slider(settings.Scale, v => settings.Scale = v, min: 32, max: 128, step: 4);
    /// </code>
    ///     It has no label of its own: put it in a <c>FormField</c>, or next to a <c>Text</c>.
    /// </summary>
    public static UINode Slider(this UIBranch branch, int value, Action<int> onChange, int min = 0, int max = 9999,
        int step = 1,
        bool disabled = false, ComponentSize size = ComponentSize.Default, Style? style = null,
        string? id = null, [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var key = UIBranch.ResolveKey(id, file, line);

        var baseStyle = SliderStyles.Get(size);
        var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

        return branch.Div(draw: r =>
        {
            var shown = Mathf.Clamp(value, min, max);

            if (disabled)
            {
                DrawDisabledSlider(r, shown, min, max);
                return;
            }

            var result = Widgets.HorizontalSlider(r, shown, min, max, true, roundTo: step);

            var next = Mathf.Clamp(Mathf.RoundToInt(result), min, max);
            if (next != value) onChange(next);
        }, style: mergedStyle, id: key);
    }

    private static void DrawDisabledSlider(Rect rect, float value, float min, float max)
    {
        _sliderRail ??= ContentFinder<Texture2D>.Get("UI/Buttons/SliderRail");
        _sliderHandle ??= ContentFinder<Texture2D>.Get("UI/Buttons/SliderHandle");

        rect.y += Mathf.Round((rect.height - 10f) / 2f);
        var track = rect;
        track.xMin += 6f;
        track.xMax -= 6f;
        var rail = new Rect(track.x, track.y + 2f, track.width, 8f);

        using (new GUIColor(new Color(0.6f, 0.6f, 0.6f, 0.4f)))
        {
            Widgets.DrawAtlas(rail, _sliderRail);
        }

        var handleX = Mathf.Clamp(track.x - 6f + track.width * Mathf.InverseLerp(min, max, value),
            track.xMin - 6f, track.xMax - 6f);
        using (new GUIColor(new Color(1f, 1f, 1f, 0.4f)))
        {
            GUI.DrawTexture(new Rect(handleX, rail.center.y - 6f, 12f, 12f), _sliderHandle);
        }
    }
}
