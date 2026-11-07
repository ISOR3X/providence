using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentHyperlink
{
    public static void Hyperlink(this UIBranch b, object target, Action<Rect> onClick)
    {
        var label = "View: " + CrumbInfo.Label(target);
        var (icon, color) = CrumbInfo.Icon(target, 32f);
        b.Button(label, icon: icon, iconColor: color, variant: ComponentVariant.Ghost, onClick: onClick, style: Box().TextColor(Widgets.NormalOptionColor).JustifyStart().Padding(0f));
    }
}
