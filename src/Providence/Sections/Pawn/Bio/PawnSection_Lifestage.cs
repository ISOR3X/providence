using Providence;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

/// <summary>Shown, not changed: the life stage follows from the age.</summary>
public class PawnSection_Lifestage() : SectionWorker<Pawn>("Life stage")
{
    public override bool ShowFor(object obj)
    {
        // The stage icons are Biotech's, and without it there are no children to tell apart.
        return ModsConfig.BiotechActive && obj is Pawn { ageTracker: not null };
    }

    protected override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var stage = t.DevelopmentalStage;
        b.FormField("Life stage",
            b2 =>
            {
                b2.Button(stage.ToString().ReadableCamelCase(), stage.Icon().Texture, disabled: true,
                    style: Box().W(StandardComponentSize.ButtonWidth_Default));
            }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }
}