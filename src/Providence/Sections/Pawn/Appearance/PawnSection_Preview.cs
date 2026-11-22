using Providence.Components;
using Verse;
using Void;
using static Void.Styles;

namespace Providence;

public class PawnSection_Preview() : SectionWorker<Pawn>("Preview", SectionCategory.General)
{
    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(draw: r =>
        {
            Widgets.ThingIcon(r, t);
        }, style: Box().Width(120f).Height(120f));
        // b.PawnPortrait(t, zoom: 1.3f, style: Box().Width(120f));
    }
}