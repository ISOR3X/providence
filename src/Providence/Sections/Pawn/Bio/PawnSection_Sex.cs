using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_Sex() : SectionWorker<Pawn>("Sex", SectionCategory.General)
{
    public override int Order => 20;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null } p && p.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.LabeledWidget("Sex", b2 => b2.Button(t.gender.GetLabel().CapitalizeFirst(), t.gender.GetIcon(),
            onClick: _ => OpenMenu(t), style: Box().Width(180f)), labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    private static void OpenMenu(Pawn pawn)
    {
        List<FloatMenuOption> options = [];
        foreach (var gender in new[] { Gender.Male, Gender.Female })
        {
            var g = gender;
            options.Add(new FloatMenuOption(g.GetLabel().CapitalizeFirst(), () => SetGender(pawn, g), g.GetIcon(),
                Color.white));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void SetGender(Pawn pawn, Gender gender)
    {
        if (pawn.gender == gender) return;
        pawn.gender = gender;

        // A head or body that belonged to the old sex would otherwise be left on the pawn.
        if (!AppearanceUtility.CanUseHeadType(pawn.story.headType, pawn))
        {
            var head = DefDatabase<HeadTypeDef>.AllDefsListForReading
                .FirstOrDefault(d => AppearanceUtility.CanUseHeadType(d, pawn));
            if (head != null) AppearanceUtility.TrySetHeadType(head, pawn);
        }

        if (!AppearanceUtility.CanUseBodyType(pawn.story.bodyType, pawn))
            AppearanceUtility.TrySetBodyType(pawn.gender == Gender.Female ? BodyTypeDefOf.Female : BodyTypeDefOf.Male,
                pawn);

        pawn.Drawer.renderer.SetAllGraphicsDirty();
    }
}
