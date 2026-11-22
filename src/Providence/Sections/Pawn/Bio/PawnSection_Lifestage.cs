using Providence;
using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>Shown, not changed: the life stage follows from the age.</summary>
public class PawnSection_Lifestage() : SectionWorker<Pawn>("Life stage", SectionCategory.General)
{
    public override int Order => 40;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { ageTracker: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var stage = t.DevelopmentalStage;
        b.LabeledWidget("Life stage",
            b2 =>
            {
                b2.Button(stage.ToString().ReadableCamelCase(), stage.Icon().Texture, disabled: true,
                    style: Box().Width(StandardComponentSize.ButtonWidth_Default));
            }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }
}
