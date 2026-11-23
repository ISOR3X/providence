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
    private static readonly StyleCache<ComponentSize> ChipStyles = new(ChipSize);

    private static readonly Style NoStyle = Box();
    private static readonly Style ChipRowStyle = Row().Gap(1).ItemsCenter();
    private static readonly Style CloseButtonStyle = Box().Px(1);
    private static readonly StyleCache<Color> ChipTextStyles = new(color => Box().TextColor(color));

    public static void Chip(this UIBranch b, string? label = null, Texture? icon = null,
        Color? iconColor = null, Action<Rect>? onClick = null, Action<Rect>? onHover = null,
        Action<Rect>? onClose = null, ComponentSize size = ComponentSize.Default, Style? style = null)
    {
        var baseStyle = ChipStyles.Get(size);
        var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

        b.Div(b2 =>
        {
            b2.Div(b3 =>
            {
                if (icon != null) b3.Icon(icon, iconColor, size: size);
                if (label != null) b3.Text(label, style: mergedStyle.color is { } textColor ? ChipTextStyles.Get(textColor) : NoStyle);
            }, draw: r =>
            {
                var clicked = Widgets.ButtonInvisible(r);
                if (onHover != null && Mouse.IsOver(r)) onHover(r);

                if (clicked && onClick != null)
                {
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    onClick.Invoke(r);
                }
            }, style: ChipRowStyle);

            if (onClose != null)
                b2.Button("×", onClick: onClose, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                    style: CloseButtonStyle);
        }, draw: r =>
        {
            ProfilerGui.Fill(r, CharacterCardUtility.StackElementBackground);
            Widgets.DrawHighlightIfMouseover(r);
        }, style: mergedStyle);
    }

    /// <summary>
    ///     Fixed sizing for one <see cref="ComponentSize" /> of chip: its height and font.
    ///     This ensures consistent styling.
    /// </summary>
    private static Style ChipSize(ComponentSize size)
    {
        var s = Row().Gap(1).ItemsCenter().Px(1);
        return size switch
        {
            ComponentSize.Small => s.H(5).TextXs(),
            ComponentSize.Default => s.H(6).TextSm(),
            ComponentSize.Large => s.H(8).TextSm(),
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }
}