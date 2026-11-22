using Verse;
using Void;

namespace Providence;

/// <summary>The body part a hediff is on. Chosen for one that is not added yet; a live hediff stays where it is.</summary>
public class HediffSection_Part() : HediffSection("Body part")
{
    public override int Order => 40;

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        HediffEditor.DrawPart(b, h.pawn, h.def, h.Part, p => h.Part = p);
    }
}
