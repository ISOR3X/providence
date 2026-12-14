using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void.Native;
using static Void.Styles;

namespace Void.Components;

public static class FormFieldComponent
{
    private static readonly Style FormFieldStyle = Row(GenUI.GapTiny).ItemsCenter();

    // The label styles come in a handful of combinations, so each is built once.
    private static readonly StyleCache<(TaffyDimension width, GameFont font, bool disabled)> FormLabelStyles = new(k =>
    {
        var s = k.width.Unit == TaffyUnit.Auto
            ? Box().Flex1().MinW(0f).NoWrap().Font(k.font)
            : Box().W(k.width).Font(k.font);
        return k.disabled ? s.TextColor(ColoredText.SubtleGrayColor) : s;
    });

    private static readonly Action<Rect> FormFieldSound = static r => MouseoverSounds.DoRegion(r);

    private static GameFont FormLabelFont(ComponentSize size)
    {
        return size switch
        {
            ComponentSize.Small => GameFont.Tiny,
            ComponentSize.Default => GameFont.Small,
            ComponentSize.Large => GameFont.Medium,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A row with a label and, next to it, whatever <paramref name="content" /> adds: usually one widget.
        ///     <paramref name="disabled" /> only greys the label, so pass it to the widget too.
        /// </summary>
        /// <param name="labelWidth">
        ///     The label's width, 100px by default. <see cref="Dimension.Auto" /> makes the label take all the room the
        ///     widget leaves (cut off with an ellipsis when it does not fit), so the widget ends up at the right edge.
        /// </param>
        /// <param name="onClick">
        ///     Called when the row is clicked anywhere, the label included; for a row whose widget is a toggle.
        /// </param>
        public UINode FormField(string label, Action<UIBranch> content, Action? onClick = null,
            TaffyDimension? labelWidth = null, bool disabled = false, ComponentSize size = ComponentSize.Default,
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var mergedStyle = style == null ? FormFieldStyle : style.Merge(FormFieldStyle);
            var labelStyle = FormLabelStyles.Get((
                labelWidth ?? Dimension.Px(StandardComponentSize.LabelSpacing_Default),
                FormLabelFont(size), disabled));

            var node = branch.Div(b =>
            {
                b.Text(label, labelStyle);
                content(b);
            }, onClick == null ? null : FormFieldSound, id: key, style: mergedStyle);

            if (onClick != null) node.OnClick(_ => onClick());
            return node;
        }

        /// <summary>A <c>Slider</c> in a <c>FormField</c>, with its value next to it.</summary>
        public UINode LabeledSlider(string label, int value, Action<int> onChange, int min = 0, int max = 9999,
            int step = 1, Func<int, string>? formatValue = null, bool disabled = false, string? id = null,
            [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
        {
            return branch.FormField(label, field =>
            {
                field.Div(row =>
                    {
                        row.Slider(value, onChange, min, max, step, style: Box().Flex1().H(UIUtility.ButtonHeight),
                            disabled: disabled);
                        row.Text(formatValue?.Invoke(value) ?? value.ToString(),
                            Box().Anchor(TextAnchor.MiddleRight).W(40f)
                                .TextColor(ColoredText.SubtleGrayColor));
                    },
                    style: Row(GenUI.GapTiny).W(StandardComponentSize.ButtonWidth_Default).JustifyBetween()
                        .ItemsCenter().H(UIUtility.ButtonHeight));
            }, disabled: disabled, id: id, file: file, line: line);
        }

        /// <summary>A <c>Checkbox</c> in a <c>FormField</c> that toggles it from anywhere on the row.</summary>
        public UINode LabeledCheckbox(string label, bool value, Action<bool> onChange,
            TaffyDimension? labelWidth = null, bool disabled = false, string? id = null,
            [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
        {
            // As wide as the label and widget of other fields together, less the checkbox itself.
            var width = labelWidth ?? Dimension.Px(StandardComponentSize.LabelSpacing_Default +
                StandardComponentSize.ButtonWidth_Default - CheckboxComponent.CheckboxSide(ComponentSize.Default));

            return branch.FormField(label, field => field.Checkbox(value, Set, disabled),
                () => Set(!value), width, disabled,
                style: Box().H(StandardComponentSize.ButtonHeight_Default), id: id, file: file, line: line);

            void Set(bool newValue)
            {
                if (disabled || newValue == value) return;
                onChange(newValue);
                // TODO: Checkbox sound
            }
        }

        /// <param name="secondColor">A second color to show, for a picker of two: see <c>ColorSwatch</c>.</param>
        public UINode LabeledColorPicker(string label, Color color, Action<ClickEvent> onClick,
            Color? secondColor = null)
        {
            return branch.FormField(label, b2 =>
            {
                b2.Button("Change...", onClick: onClick,
                    style: Box().W(StandardComponentSize.ButtonWidth_Default - 24f - 4f));
                b2.ColorSwatch(color,
                    style: Box().H(StandardComponentSize.ButtonHeight_Default)
                        .W(StandardComponentSize.ButtonHeight_Default),
                    secondColor: secondColor);
            }, labelWidth: StandardComponentSize.LabelSpacing_Large);
        }
    }
}