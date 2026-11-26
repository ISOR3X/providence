using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

public class PawnSection_Age() : SectionWorker<Pawn>("Age", SectionCategory.General)
{
    public override int Order => 30;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { ageTracker: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var tracker = t.ageTracker;

        b.Div(b2 =>
        {
            b2.LabeledWidget("Biological age",
                b3 => b3.InputNumber(tracker.AgeBiologicalYears, v => SetAge(v),
                    style: Box().Width(StandardComponentSize.ButtonWidth_Default)),
                labelWidth: 140f )
                .OnHover(Widgets.DrawHighlight).Tooltip(() => t.ageTracker.AgeTooltipString);
            b2.LabeledWidget("Chronological age",
                b3 => b3.InputNumber(tracker.AgeChronologicalYears, v => SetAge(chrono: v),
                    style: Box().Width(StandardComponentSize.ButtonWidth_Default)),
                labelWidth: 140f)
                .OnHover(Widgets.DrawHighlight).Tooltip(() => t.ageTracker.AgeTooltipString);
        }, style: Column(GenUI.GapTiny));
        return;


        void SetAge(int? bio = null, int? chrono = null)
        {
            if (bio is { } bv)
            {
                var min = tracker.Adult ? Mathf.FloorToInt(tracker.AdultMinAge) : 0;
                tracker.AgeBiologicalTicks = (long)Mathf.Max(bv, min) * GenDate.TicksPerYear;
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