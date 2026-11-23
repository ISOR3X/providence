using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;

namespace Providence;

public class HediffSection_TendQuality() : HediffSection("Tend quality")
{
    public override int Order => 50;

    protected override bool Applies(Hediff h)
    {
        return h.TryGetComp<HediffComp_TendDuration>() != null;
    }

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var tend = h.TryGetComp<HediffComp_TendDuration>();

        var untended = !tend.IsTended;
        b.LabeledSlider("Tend quality", Mathf.RoundToInt(untended ? 0f : tend.tendQuality * 100f),
            v => tend.tendQuality = v / 100f, 0, 100, formatValue: v => $"{v}%", disabled: untended,
            onHover: Why(untended ? $"{h.LabelCap} is not tended." : null));
    }
}
