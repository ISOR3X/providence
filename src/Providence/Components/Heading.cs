using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentHeading
{
    /// <param name="first">The first heading in a list has no top margin, so the list does not start with a gap.</param>
    public static void Heading(this UIBranch b, string label, bool first = false)
    {
        b.Div(b2 => { b2.Text(label); }, r =>
            {
                using (new GUIColor(Widgets.SeparatorLineColor))
                {
                    Widgets.DrawLineHorizontal(0.0f, r.yMax, r.width);
                }
            },
            style: Box().TextColor(Widgets.SeparatorLabelColor).MarginTop(first ? 0f : GenUI.GapSmall)
                .MarginBottom(GenUI.GapTiny));
    }
}