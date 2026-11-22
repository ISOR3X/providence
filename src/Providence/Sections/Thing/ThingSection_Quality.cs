using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class ThingSection_Quality() : ThingSection("Quality")
{
    public override int Order => 30;

    protected override bool Applies(Thing thing)
    {
        return thing.HasComp<CompQuality>();
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var comp = t.TryGetComp<CompQuality>();
        b.LabeledWidget("Quality", b2 => b2.Button(comp.Quality.GetLabel().CapitalizeFirst(),
            onClick: _ => OpenQualityChangeMenuFor(t),
            style: Box().Width(180f)));
    }

    public static void OpenQualityChangeMenuFor(Thing thing)
    {
        var comp = thing.TryGetComp<CompQuality>();
        Find.WindowStack.Add(new FloatMenu(QualityUtility.AllQualityCategories.Select(q =>
            new FloatMenuOption(q.GetLabel().CapitalizeFirst(),
                () => comp.SetQuality(q, ArtGenerationContext.Outsider))).ToList()));
    }
}
