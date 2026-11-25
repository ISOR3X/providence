using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentChip
{
    // Cache base styles to that they are not created newly on every button call.
    // Note that these return mutable values and should therefore not be modified.
    private static readonly StyleCache<ComponentSize> ChipStyles = new(k =>
    {
        var m = ChipMetrics.For(k);
        return Row(GenUI.GapTiny).ItemsCenter().Height(m.Height).PadX(GenUI.GapTiny).Font(m.Font);
    });

    private static readonly Style NoStyle = Box();
    private static readonly Style ChipRowStyle = Row(GenUI.GapTiny).ItemsCenter();
    private static readonly Style CloseButtonStyle = Box().PadX(GenUI.GapTiny);
    private static readonly StyleCache<Color> ChipTextStyles = new(color => Box().TextColor(color));

    public static void Chip(this UIBranch b, string? label = null, Texture? icon = null,
        Color? iconColor = null, Action<Rect>? onClick = null, Action<Rect>? onHover = null,
        Action<Rect>? onClose = null, ComponentSize size = ComponentSize.Default, Style? style = null)
    {
        var baseStyle = ChipStyles.Get(size);
        var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

        var chip = b.Div(b2 =>
        {
            b2.Div(b3 =>
            {
                if (icon != null) b3.Icon(icon, iconColor, size: size);
                if (label != null) b3.Text(label, style: mergedStyle.color is { } textColor ? ChipTextStyles.Get(textColor) : NoStyle);
            }, style: ChipRowStyle);

            if (onClose != null)
                b2.Button("×", onClick: onClose, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                    style: CloseButtonStyle);
        }, draw: r =>
        {
            MouseoverSounds.DoRegion(r);
            ProfilerGui.Fill(r, CharacterCardUtility.StackElementBackground);
            Widgets.DrawHighlightIfMouseover(r);
        }, style: mergedStyle);

        // The close button is a child of the chip and takes its own clicks first.
        if (onClick != null)
            chip.OnClick(e =>
            {
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
                onClick(e.Rect);
            });
        if (onHover != null) chip.OnHover(onHover);
    }

    /// <summary>
    ///     Fixed sizing for one <see cref="ComponentSize" /> of chip.
    ///     This ensures consistent styling.
    /// </summary>
    private readonly record struct ChipMetrics(
        float Height,
        GameFont Font)
    {
        public static ChipMetrics For(ComponentSize size)
        {
            return size switch
            {
                ComponentSize.Small => new ChipMetrics(20f, GameFont.Tiny),
                ComponentSize.Default => new ChipMetrics(24f, GameFont.Small),
                ComponentSize.Large => new ChipMetrics(30f, GameFont.Small),
                _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
            };
        }
    }
}