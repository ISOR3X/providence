using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentLabeledWidget
{
    private static readonly Style WidgetStyle = Row(GenUI.GapTiny).ItemsCenter();

    // The label styles come in a handful of combinations, so each is built once.
    private static readonly StyleCache<(TaffyDimension width, GameFont font, bool disabled)> LabelStyles = new(k =>
    {
        var s = k.width.Unit == TaffyUnit.Auto
            ? Box().Flex1().MinWidth(0f).NoWrap().Font(k.font)
            : Box().Width(k.width).Font(k.font);
        return k.disabled ? s.TextColor(ColoredText.SubtleGrayColor) : s;
    });

    /// <param name="labelWidth">
    ///     The label's width, 100px by default. <see cref="Dimension.Auto" /> makes the label take all the room the
    ///     widget leaves (cut off with an ellipsis when it does not fit), so the widget ends up at the right edge.
    /// </param>
    /// <param name="onClick">
    ///     Called when the row is clicked anywhere, the label included; for a row whose widget is a toggle.
    /// </param>
    public static UINode LabeledWidget(this UIBranch b, string label, Action<UIBranch> builder,
        Action<Rect>? onHover = null, TaffyDimension? labelWidth = null, bool disabled = false,
        ComponentSize size = ComponentSize.Default,
        Style? style = null, string? id = null, Action? onClick = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        labelWidth ??= Dimension.Px(100f);

        var key = UIBranch.ResolveKey(id, file, line);

        var mergedStyle = style == null ? WidgetStyle : style.Merge(WidgetStyle);

        var labelStyle = LabelStyles.Get((labelWidth.Value, SizeToFont(size), disabled));

        Action<Rect>? draw = onHover == null && onClick == null
            ? null
            : r =>
            {
                if (onHover != null) Widgets.DrawHighlightIfMouseover(r);
                if (onClick != null) MouseoverSounds.DoRegion(r);
            };

        var node = b.Div(b2 =>
        {
            b2.Text(label, labelStyle);
            builder(b2);
        }, draw, id: key, style: mergedStyle);

        if (onClick != null) node.OnClick(_ => onClick());
        if (onHover != null) node.OnHover(onHover);
        return node;
    }

    public static void LabeledSlider(this UIBranch b, string label, int value, Action<int> onChange, int min = 0,
        int max = 9999, int step = 1, bool disabled = false, Func<int, string>? formatValue = null,
        Action<Rect>? onHover = null)
    {
        b.LabeledWidget(label, b2 =>
        {
            b2.Div(b3 =>
                {
                    b3.Slider(value, onChange, min, max, step, style: Box().Flex1().Height(UIUtility.ButtonHeight),
                        disabled: disabled);
                    b3.Text(formatValue?.Invoke(value) ?? value.ToString(),
                        style: Box().Anchor(TextAnchor.MiddleRight).Width(40f).TextColor(ColoredText.SubtleGrayColor));
                },
                style: Row(GenUI.GapTiny).Width(StandardComponentSize.ButtonWidth_Default).JustifyBetween()
                    .ItemsCenter().Height(UIUtility.ButtonHeight));
        }, onHover: onHover, disabled: disabled);
    }

    public static void LabeledCheckbox(this UIBranch b, string label, bool value, Action<bool> onChange,
        TaffyDimension? labelWidth = null, bool disabled = false, Action<Rect>? onHover = null)
    {
        labelWidth ??= Dimension.Px(100f + StandardComponentSize.ButtonWidth_Default - 24f);

        b.LabeledWidget(label, b2 => b2.Checkbox(value, Set, disabled: disabled), onClick: () => Set(!value),
            labelWidth: labelWidth, disabled: disabled, onHover: onHover, style: Box().Height(StandardComponentSize.ButtonHeight_Default));
        return;

        void Set(bool newValue)
        {
            if (disabled || newValue == value) return;
            onChange.Invoke(newValue);
            // TODO: Checkbox sound
        }
    }

    private static GameFont SizeToFont(ComponentSize size)
    {
        return size switch
        {
            ComponentSize.Small => GameFont.Tiny,
            ComponentSize.Default => GameFont.Small,
            ComponentSize.Large => GameFont.Medium,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }
}