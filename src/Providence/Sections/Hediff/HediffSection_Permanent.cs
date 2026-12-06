using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;

namespace Providence;

public class HediffSection_Permanent() : HediffSection("Permanent")
{
    protected override bool Applies(Hediff h)
    {
        return h.TryGetComp<HediffComp_GetsPermanent>() != null;
    }

    protected override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var permanent = h.TryGetComp<HediffComp_GetsPermanent>();
        b.LabeledCheckbox("Permanent", permanent.IsPermanent, v => permanent.IsPermanent = v);
    }
}
