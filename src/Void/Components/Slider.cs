using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    // Cached base styles; they are shared, so they must not be modified.
    private static readonly StyleCache<ComponentSize> SliderStyles = new(size => Box().Width(150f)
        .Height(SliderHeight(size)).FlexNone());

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

    extension(UIBranch branch)
    {
        /// <summary>
        ///     Adds a horizontal slider leaf for a whole number between <paramref name="min" /> and
        ///     <paramref name="max" />, moving in steps of <paramref name="step" />. The value passed in is the source of
        ///     truth every frame; <paramref name="onChange" /> fires from the draw callback with the new value when it is
        ///     dragged, as with <c>Input</c>.
        ///     <code>
        /// row.Slider(settings.Scale, v => settings.Scale = v, min: 32, max: 128, step: 4);
        /// </code>
        ///     It has no label of its own: put it in a <c>LabeledWidget</c>, or next to a <c>Text</c>.
        /// </summary>
        public UINode Slider(int value, Action<int> onChange, int min = 0, int max = 9999, int step = 1,
            bool disabled = false, ComponentSize size = ComponentSize.Default, Style? style = null,
            string? id = null, [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var baseStyle = SliderStyles.Get(size);
            var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

            return branch.Div(draw: r =>
            {
                var shown = Mathf.Clamp(value, min, max);
                var result = Widgets.HorizontalSlider(r, shown, min, max, true, roundTo: step);

                if (disabled) return;

                var next = Mathf.Clamp(Mathf.RoundToInt(result), min, max);
                if (next != value) onChange(next);
            }, style: mergedStyle, id: key);
        }
    }
}
