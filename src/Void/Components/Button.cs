using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    // Cache base styles to that they are not created newly on every button call.
    // Note that these return mutable values and should therefore not be modified.
    private static readonly StyleCache<(ComponentSize size, bool block, bool iconOnly)> ButtonStyles = new(k =>
    {
        var s = ButtonSize(k.size);
        // By default, the button has a fixed size. Setting it to block makes it width: 100%.
        // This is inspired by the API for https://ui.nuxt.com/docs/components/button
        if (k.block) s.WFull();
        // No padding if we only have an icon; the button is square instead.
        if (k.iconOnly) s.Px(0).W(k.size.ControlStep());
        return s;
    });

    private static readonly StyleCache<(ComponentSize size, Color? color)> ButtonLabelStyles = new(k =>
        Box().Shrink().MinW(0).TextNowrap().Font(ButtonFont(k.size)).TextColor(k.color));

    /// <summary>
    ///     Like <see cref="Verse.Widgets.DrawButtonGraphic" />, but the hover state is passed in so that a disabled
    ///     button has none. The atlas is drawn in the current <c>GUI.color</c>, which is how a button gets tinted.
    /// </summary>
    private static void DrawSolidButton(Rect rect, bool hovered)
    {
        var atlas = Widgets.ButtonBGAtlas;

        if (hovered)
        {
            atlas = Widgets.ButtonBGAtlasMouseover;
            if (UnityEngine.Input.GetMouseButton(0)) atlas = Widgets.ButtonBGAtlasClick;
        }

        Widgets.DrawAtlas(rect, atlas);
    }

    extension(UIBranch branch)
    {
        public UINode Button(string? label = null, Texture? icon = null,
            Color? iconColor = null, Action<Rect>? onClick = null, Action<Rect>? onHover = null,
            bool block = false, bool disabled = false, ComponentSize size = ComponentSize.Default,
            ComponentVariant variant = ComponentVariant.Soft,
            ComponentColor color = ComponentColor.Primary,
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            var iconOnly = label == null && icon != null;

            var baseStyle = ButtonStyles.Get((size, block, iconOnly));
            var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

            var textColor = mergedStyle.color ?? variant.TextColor(color, disabled);

            return branch.Div(draw: r =>
            {
                var clicked = Widgets.ButtonInvisible(r);

                variant.Draw(r, color, disabled, DrawSolidButton);

                if (onHover != null && Mouse.IsOver(r))
                    onHover(r);

                if (clicked && !disabled)
                {
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    onClick?.Invoke(r);
                }
            }, builder: b =>
            {
                if (icon != null)
                    b.Icon(icon, iconColor ?? Color.white, size);
                if (label != null)
                    b.Text(label, ButtonLabelStyles.Get((size, textColor)));
            }, style: mergedStyle, id: key);
        }
    }

    /// <summary>
    ///     Fixed sizing for one <see cref="ComponentSize" /> of button: its height, padding and the gap between icon
    ///     and label. This ensures consistent styling.
    /// </summary>
    private static Style ButtonSize(ComponentSize size)
    {
        var s = Box().Flex().H(size).ItemsCenter().JustifyCenter().GapY(0);
        return size switch
        {
            ComponentSize.Small => s.Px(3).GapX(1),
            ComponentSize.Default => s.Px(5).GapX(2),
            ComponentSize.Large => s.Px(13).GapX(2),
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }

    private static GameFont ButtonFont(ComponentSize size)
    {
        return size == ComponentSize.Small ? GameFont.Tiny : GameFont.Small;
    }
}