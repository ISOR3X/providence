using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;

public class PawnSection_Age() : SectionWorker<Pawn>("Age", SectionCategory.General)
{
    public override bool ShowFor(object obj) => obj is Pawn { ageTracker: not null };

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var tracker = t.ageTracker;

        b.Div(b2 =>
        {
            b2.LabeledWidget("Biological", b3 => b3.InputNumber(tracker.AgeBiologicalYears, t => SetAge(bio: t)), onHover: r => TooltipHandler.TipRegion(r, t.ageTracker.AgeTooltipString));
            b2.LabeledWidget("Chronological", b3 => b3.InputNumber(tracker.AgeChronologicalYears, t => SetAge(chrono: t)), onHover: r => TooltipHandler.TipRegion(r, t.ageTracker.AgeTooltipString));
        }, style: new Style { display = TaffyDisplay.Flex, flexDirection = TaffyFlexDirection.Column, gap = new TaffyAxes(GenUI.GapSmall) });


        void SetAge(int? bio = null, int? chrono = null)
        {
            if (bio is { } b)
            {
                var min = tracker.Adult ? Mathf.FloorToInt(tracker.AdultMinAge) : 0;
                tracker.AgeBiologicalTicks = (long)Mathf.Max(b, min) * GenDate.TicksPerYear;
            }

            if (chrono is { } c)
                tracker.AgeChronologicalTicks = (long)c * GenDate.TicksPerYear;

            // Same as <see cref="PawnGenerator.GenerateRandomAge"/>
            if (tracker.AgeBiologicalTicks > tracker.AgeChronologicalTicks)
                tracker.AgeChronologicalTicks = tracker.AgeBiologicalTicks;
            tracker.ResetAgeReversalDemand(Pawn_AgeTracker.AgeReversalReason.Initial, true);
        }
    }
}
