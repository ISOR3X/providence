using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;

namespace Providence.Components;

public static class ComponentLabeledWidget
{
    private static readonly Style _widgetLabelStyle = new() { width = Dimension.Px(100f) };
    private static readonly Style _widgetStyle = new() { display = TaffyDisplay.Flex, alignItems = TaffyAlignItems.Center, gap = new TaffyAxes(16f, 8f) };

    public static UINode LabeledWidget(this UIBranch b, string label, Action<UIBranch> builder, Action<Rect>? onHover = null, Style? style = null, string? id = null, [CallerFilePath] string? file = null,
    [CallerLineNumber] int line = 0)
    {
        var key = UIBranch.ResolveKey(id, file, line);
        var mergedStyle = style == null ? _widgetStyle : style.Merge(_widgetStyle);
        return b.Div(b2 =>
        {
            b2.Text(label, style: _widgetLabelStyle);
            builder(b2);
        }, draw: r =>
        {
            Widgets.DrawHighlightIfMouseover(r);
            onHover?.Invoke(r);
        }, style: mergedStyle);
    }
}
