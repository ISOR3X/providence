using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;

namespace Providence;

public class HediffSection_Tend() : HediffSection("Tend")
{
    public override int Order => 50;

    protected override bool Applies(Hediff h)
    {
        return h.TryGetComp<HediffComp_TendDuration>() != null;
    }

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var tend = h.TryGetComp<HediffComp_TendDuration>();
        var live = !ctx.IsDraft;

        b.LabeledCheckbox("Tended", tend.IsTended, v => SetTended(h, tend, v, live));

        var untended = !tend.IsTended;
        b.LabeledSlider("Tend quality", Mathf.RoundToInt(untended ? 0f : tend.tendQuality * 100f),
            v => tend.tendQuality = v / 100f, 0, 100, formatValue: v => $"{v}%", disabled: untended,
            onHover: HediffEditor.Why(untended ? $"{h.LabelCap} is not tended." : null));
    }

    private static void SetTended(Hediff h, HediffComp_TendDuration tend, bool tended, bool live)
    {
        if (!tended)
        {
            tend.tendTicksLeft = -1;
            tend.tendQuality = 0f;
        }
        else if (live) h.Tended(1f, 1f);
        else
        {
            // Not through the hediff: tending tells the pawn's health, which a hediff it does not have yet is not in.
            tend.tendTicksLeft = tend.TProps.TendIsPermanent ? 1 : tend.TProps.TendTicksFull;
            tend.tendQuality = 1f;
        }
    }
}
