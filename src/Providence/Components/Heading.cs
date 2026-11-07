using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;

namespace Providence.Components;

public static class ComponentHeading
{
    /// <param name="first">The first heading in a list has no top margin, so the list does not start with a gap.</param>
    public static void Heading(this UIBranch b, string label, bool first = false)
    {
        b.Div(b2 =>
        {
            b2.Text(label);
        }, draw: r =>
        {
            using (new GUIColor(Widgets.SeparatorLineColor))
                Widgets.DrawLineHorizontal(0.0f, r.yMax, r.width);
        }, style: new Style { color = Widgets.SeparatorLabelColor, margin = new TaffyEdges(first ? 0f : GenUI.GapLabel, 0f, GenUI.GapTiny, 0f) });
    }
}
