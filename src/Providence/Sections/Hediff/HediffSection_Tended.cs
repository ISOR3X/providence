using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;

namespace Providence;

public class HediffSection_Tended() : HediffSection("Tend")
{
    public override int Order => 50;

    protected override bool Applies(Hediff h)
    {
        return h.TryGetComp<HediffComp_TendDuration>() != null;
    }

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var tend = h.TryGetComp<HediffComp_TendDuration>();

        b.LabeledCheckbox("Tended", tend.IsTended, v => SetTended(h, tend, v));
    }

    private static void SetTended(Hediff h, HediffComp_TendDuration tend, bool tended)
    {
        if (!tended)
        {
            tend.tendTicksLeft = -1;
            tend.tendQuality = 0f;
        }
        else h.Tended(1f, 1f);
    }
}
