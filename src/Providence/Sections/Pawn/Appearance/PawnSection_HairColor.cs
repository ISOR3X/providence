using Providence;
using Verse;
using Void;
using Void.Components;

public class PawnSection_HairColor() : SectionWorker<Pawn>("Hair color")
{
    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null, style: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    protected override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var color = t.story.HairColor;
        b.LabeledColorPicker("Hair color", color, _ => Open(t, ctx));
    }

    private static void Open(Pawn pawn, IEditorContext ctx)
    {
        var original = pawn.story.HairColor;
        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, original,
            c => PawnAppearance.TrySetHairColor(c, pawn), PawnAppearance.GetHairColorsFor(pawn), "Hair color",
            c => PawnAppearance.TrySetHairColor(c, pawn),
            () => PawnAppearance.TrySetHairColor(original, pawn)));
    }
}