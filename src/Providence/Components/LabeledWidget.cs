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
    public static UINode LabeledWidget(this UIBranch b, string label, Action<UIBranch> builder,
        Action<Rect>? onHover = null,float labelWidth = 100f, ComponentSize size = ComponentSize.Default,Style? style = null, string? id = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        var key = UIBranch.ResolveKey(id, file, line);
        
        var widgetStyle = Row(new TaffyAxes(16f, 8f)).ItemsCenter();
        var mergedStyle = style == null ? widgetStyle : style.Merge(widgetStyle);
        
        return b.Div(b2 =>
        {
            b2.Text(label, Box().Width(labelWidth).Font(SizeToFont(size)));
            builder(b2);
        }, r =>
        {
            Widgets.DrawHighlightIfMouseover(r);
            onHover?.Invoke(r);
        },id: key, style: mergedStyle);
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