using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentHeading
{
    private static readonly Style FirstStyle = Box().TextColor(Widgets.SeparatorLabelColor).MarginBottom(GenUI.GapTiny);

    private static readonly Style LaterStyle =
        Box().TextColor(Widgets.SeparatorLabelColor).MarginTop(GenUI.GapSmall).MarginBottom(GenUI.GapTiny);

    /// <param name="first">The first heading in a list has no top margin, so the list does not start with a gap.</param>
    public static void Heading(this UIBranch b, string label, bool first = false)
    {
        b.HeadingNode(label, first);
    }

    /// <summary><see cref="Heading" />, giving back its node, for a layout that may hide it again.</summary>
    internal static UINode HeadingNode(this UIBranch b, string label, bool first = false,
        [System.Runtime.CompilerServices.CallerFilePath] string? file = null,
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        return b.Div(b2 => { b2.Text(label); }, r =>
            {
                using (new GUIColor(Widgets.SeparatorLineColor))
                {
                    Widgets.DrawLineHorizontal(r.x, r.yMax, r.width);
                }
            },
            style: first ? FirstStyle : LaterStyle, file: file, line: line);
    }
}