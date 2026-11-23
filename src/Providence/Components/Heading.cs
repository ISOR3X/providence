using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentHeading
{
    private static readonly Style FirstStyle = Box().TextColor(Widgets.SeparatorLabelColor).Mb(1);

    private static readonly Style LaterStyle =
        Box().TextColor(Widgets.SeparatorLabelColor).Mt(2).Mb(1);

    /// <param name="first">The first heading in a list has no top margin, so the list does not start with a gap.</param>
    public static void Heading(this UIBranch b, string label, bool first = false)
    {
        b.Div(b2 => { b2.Text(label); }, r =>
            {
                using (new GUIColor(Widgets.SeparatorLineColor))
                {
                    Widgets.DrawLineHorizontal(r.x, r.yMax, r.width);
                }
            },
            style: first ? FirstStyle : LaterStyle);
    }
}