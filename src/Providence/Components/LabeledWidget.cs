using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentLabeledWidget
{
    /// <param name="labelWidth">
    ///     The label's width, 100px by default. <see cref="Dimension.Auto" /> makes the label take all the room the
    ///     widget leaves (cut off with an ellipsis when it does not fit), so the widget ends up at the right edge.
    /// </param>
    /// <param name="onClick">
    ///     Called when the row is clicked anywhere, the label included; for a row whose widget is a toggle.
    /// </param>
    public static UINode LabeledWidget(this UIBranch b, string label, Action<UIBranch> builder,
        Action<Rect>? onHover = null, TaffyDimension? labelWidth = null, ComponentSize size = ComponentSize.Default,
        Style? style = null, string? id = null, Action? onClick = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        labelWidth ??= Dimension.Px(100f);

        var key = UIBranch.ResolveKey(id, file, line);

        var widgetStyle = Row(GenUI.GapTiny).ItemsCenter();
        var mergedStyle = style == null ? widgetStyle : style.Merge(widgetStyle);

        var labelStyle = labelWidth.Value.Unit == TaffyUnit.Auto
            ? Box().Flex1().MinWidth(0f).NoWrap().Font(SizeToFont(size))
            : Box().Width(labelWidth.Value).Font(SizeToFont(size));

        return b.Div(b2 =>
        {
            b2.Text(label, labelStyle);
            builder(b2);
        }, r =>
        {
            Widgets.DrawHighlightIfMouseover(r);
            onHover?.Invoke(r);
            if (onClick != null && Widgets.ButtonInvisible(r)) onClick();
        }, id: key, style: mergedStyle);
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