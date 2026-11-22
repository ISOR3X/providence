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

        b.LabeledCheckbox("Tended", tend.IsTended, v => SetTended(h, tend, v));

        var untended = !tend.IsTended;
        b.LabeledSlider("Tend quality", Mathf.RoundToInt(untended ? 0f : tend.tendQuality * 100f),
            v => tend.tendQuality = v / 100f, 0, 100, formatValue: v => $"{v}%", disabled: untended,
            onHover: Why(untended ? $"{h.LabelCap} is not tended." : null));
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
