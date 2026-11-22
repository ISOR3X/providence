using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;

namespace Providence;

public class HediffSection_Bleeding() : HediffSection("Bleeding")
{
    public override int Order => 70;

    protected override bool Applies(Hediff h)
    {
        return h.Bleeding;
    }

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        b.LabeledWidget("Bleeding", b2 => b2.Text($"{h.BleedRateScaled.ToStringPercent()} per day"),
            onHover: r => TooltipHandler.TipRegion(r,
                "Calculated from severity, body part and race, and stops once the injury is tended, permanent or old. Can't be edited directly."));
    }
}
