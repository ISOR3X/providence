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
        var m = ButtonMetrics.For(k.size);
        // No padding if we only have an icon; the button is square instead.
        var paddingInline = k.iconOnly ? 0f : m.Padding;
        var s = Box().Flex().Height(m.Height).ItemsCenter().JustifyCenter().GapX(m.IconGap).GapY(0f)
            .PadX(paddingInline);
        // By default, the button has a fixed size. Setting it to block makes it width: 100%.
        // This is inspired by the API for https://ui.nuxt.com/docs/components/button
        if (k.block) s.WidthFull();
        if (k.iconOnly) s.Width(m.Height);
        return s;
    });

    private static readonly StyleCache<(ComponentSize size, Color? color)> ButtonLabelStyles = new(k =>
        Box().Shrink().MinWidth(0f).NoWrap().Font(ButtonMetrics.For(k.size).Font).TextColor(k.color));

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

    private static readonly Action<ClickEvent> SwallowClick = static _ => { };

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

            var node = branch.Div(draw: r =>
            {
                // What Widgets.ButtonInvisible did besides the click: the sound of the mouse coming over a button.
                MouseoverSounds.DoRegion(r);
                variant.Draw(r, color, disabled, DrawSolidButton);
            }, builder: b =>
            {
                if (icon != null)
                    b.Icon(icon, iconColor ?? Color.white, size);
                if (label != null)
                    b.Text(label, ButtonLabelStyles.Get((size, textColor)));
            }, style: mergedStyle, id: key);

            // A button takes a click also when it does nothing (disabled, or no handler), so it does not go on to
            // whatever is under it.
            node.OnClick(disabled || onClick == null ? SwallowClick : e =>
            {
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
                onClick(e.Rect);
            });
            if (onHover != null) node.OnHover(onHover);
            return node;
        }
    }

    /// <summary>
    ///     Fixed sizing for one <see cref="ComponentSize" /> of button.
    ///     This ensures consistent styling.
    /// </summary>
    private readonly record struct ButtonMetrics(
        float Padding,
        float Height,
        float IconGap,
        GameFont Font)
    {
        public static ButtonMetrics For(ComponentSize size)
        {
            return size switch
            {
                ComponentSize.Small => new ButtonMetrics(12f, 20f, 4f, GameFont.Tiny),
                ComponentSize.Default => new ButtonMetrics(GenUI.GapLabel, UIUtility.ButtonHeight, 6f,
                    GameFont.Small),
                ComponentSize.Large => new ButtonMetrics(52f, Widgets.BackButtonHeight, 6f, GameFont.Small),
                _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
            };
        }
    }
}