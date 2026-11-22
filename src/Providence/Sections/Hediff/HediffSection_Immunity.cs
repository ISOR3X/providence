using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;

namespace Providence;

/// <summary>
///     The immunity to a disease, which the pawn holds per disease and not the hediff. The slider is the natural
///     immunity, the one that grows while sick; something that makes the pawn immune (a drug, an implant, a gene)
///     is shown under it, as it works whatever the slider says. A draft has no immunity yet.
/// </summary>
public class HediffSection_Immunity() : HediffSection("Immunity")
{
    public override int Order => 30;

    protected override bool Applies(Hediff h)
    {
        return h.TryGetComp<HediffComp_Immunizable>() != null;
    }

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var live = !ctx.IsDraft;
        var handler = h.pawn.health.immunity;
        var record = handler.ImmunityListForReading.FirstOrDefault(r => r.hediffDef == h.def);
        b.LabeledSlider("Immunity", Mathf.RoundToInt((live ? record?.immunity ?? 0f : 0f) * 100f), v =>
            {
                if (record == null)
                {
                    record = new ImmunityRecord { hediffDef = h.def, source = h.def };
                    handler.ImmunityListForReading.Add(record);
                }

                record.immunity = v / 100f;
            }, 0, 100, formatValue: v => $"{v}%", disabled: !live,
            onHover: HediffEditor.Why(live ? null : "immunity can be set once the hediff is added."));

        if (!live) return;

        var cause = handler.AnyHediffMakesFullyImmuneTo(h.def, out var source) ? source.LabelCap
            : handler.AnyGeneMakesFullyImmuneTo(h.def) ? "A gene" : null;
        if (cause == null) return;

        b.LabeledWidget("Immune via", b2 => b2.Text(cause), onHover: r => TooltipHandler.TipRegion(r,
            $"{cause} makes {h.pawn.LabelShortCap} immune to {h.def.label} (at least 65%), whatever the slider says."));
    }
}
