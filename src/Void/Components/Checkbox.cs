using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    // Cached base styles; they are shared, so they must not be modified.
    private static readonly StyleCache<ComponentSize> CheckboxStyles = new(size =>
        Box().Size(CheckboxSide(size)).FlexNone());

    /// <summary>The side of the checkbox, in steps.</summary>
    private static int CheckboxSide(ComponentSize size)
    {
        return size switch
        {
            ComponentSize.Small => 5,
            ComponentSize.Default => 6,
            ComponentSize.Large => 7,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     Adds a checkbox leaf. The value passed in is the source of truth every frame; <paramref name="onChange" />
        ///     fires from the draw callback with the new value when it is clicked, as with <c>Input</c>.
        ///     <code>
        /// row.Checkbox(settings.Enabled, v => settings.Enabled = v);
        /// </code>
        ///     It has no label of its own: put it in a <c>LabeledWidget</c>, or next to a <c>Text</c>.
        /// </summary>
        public UINode Checkbox(bool value, Action<bool> onChange, Action<Rect>? onHover = null, bool disabled = false,
            ComponentSize size = ComponentSize.Default, Style? style = null, string? id = null,
            [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var baseStyle = CheckboxStyles.Get(size);
            var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

            return branch.Div(draw: r =>
            {
                // Square, even if a style stretched it.
                var side = Mathf.Min(r.width, r.height);
                Widgets.CheckboxDraw(r.x, r.y, value, disabled, side);

                if (onHover != null && Mouse.IsOver(r)) onHover(r);

                if (disabled || !Widgets.ButtonInvisible(r)) return;

                (value ? SoundDefOf.Checkbox_TurnedOff : SoundDefOf.Checkbox_TurnedOn).PlayOneShotOnCamera();
                onChange(!value);
            }, style: mergedStyle, id: key);
        }
    }
}