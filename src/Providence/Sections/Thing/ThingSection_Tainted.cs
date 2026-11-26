using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class ThingSection_Tainted() : ThingSection("Tainted")
{
    public override int Order => 70;

    protected override bool Applies(Thing thing)
    {
        return thing is Apparel;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var apparel = (Apparel)t;
        b.LabeledCheckbox("Worn by corpse", apparel.WornByCorpse, v => apparel.WornByCorpse = v)
            .OnHover(Widgets.DrawHighlight).Tooltip(() => "Tainted apparel gives a mood penalty to whoever wears it.");
    }
}
