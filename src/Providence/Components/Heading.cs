using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;

namespace Providence.Components;

public static class ComponentHeading
{
    public static void Heading(this UIBranch b, string label)
    {
        b.Div(b2 =>
        {
            b.Text(label);
        }, draw: r =>
        {
            using (new GUIColor(Widgets.SeparatorLineColor))
                Widgets.DrawLineHorizontal(0.0f, r.yMax, r.width);
        }, style: new Style { color = Widgets.SeparatorLabelColor, margin = new TaffyEdges(0f, 0f, GenUI.GapTiny, 0f) });
    }
}
