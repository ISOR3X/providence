using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class ThingSection_HitPoints() : ThingSection("Hit points")
{
    protected override bool Applies(Thing thing)
    {
        return thing.def.useHitPoints;
    }

    protected override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var max = t.MaxHitPoints;
        b.LabeledSlider("Hit points", t.HitPoints, v => t.HitPoints = v, 1, max,
            formatValue: i => $"{((float)t.HitPoints / max).ToStringPercent()}");
    }
}
