using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_HairColor() : SectionWorker<Pawn>("Hair color", SectionCategory.Appearance)
{
    public override int Order => 40;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null, style: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var color = t.story.HairColor;
        b.LabeledColorPicker("Hair color", color, onClick: _ => Open(t, ctx));
    }

    private static void Open(Pawn pawn, IEditorContext ctx)
    {
        var original = pawn.story.HairColor;
        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, original,
            c => PawnAppearance.TrySetHairColor(c, pawn), PawnAppearance.GetHairColorsFor(pawn), "Hair color",
            onPreview: c => PawnAppearance.TrySetHairColor(c, pawn),
            onRevert: () => PawnAppearance.TrySetHairColor(original, pawn)));
    }
}
