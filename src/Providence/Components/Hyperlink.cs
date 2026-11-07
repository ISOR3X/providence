using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;

namespace Providence.Components;

public static class ComponentHyperlink
{
    public static void Hyperlink(this UIBranch b, object target, Action<Rect> onClick)
    {
        var label = "View: " + CrumbInfo.Label(target);
        var (icon, color) = CrumbInfo.Icon(target, 32f);
        b.Button(label, icon: icon, iconColor: color, variant: ComponentVariant.Ghost, onClick: onClick, style: new Style { color = Widgets.NormalOptionColor, justifyContent = TaffyAlignContent.Start, padding = new TaffyEdges(Dimension.Px(0f)) });
    }
}
