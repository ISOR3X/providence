using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>How old the hediff is. Only for one on a pawn: the game resets the age when a hediff is added.</summary>
public class HediffSection_Age() : HediffSection("Age")
{
    public override int Order => 40;

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        b.LabeledWidget("Age (days)", w => w.InputNumber(h.ageTicks / GenDate.TicksPerDay,
            v => h.ageTicks = v * GenDate.TicksPerDay, style: Box().Width(StandardComponentSize.ButtonWidth_Default)));
    }
}
