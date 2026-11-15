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
        b.LabeledWidget("Hair color", b2 =>
        {
            b2.Button("Change...", onClick: _ => Open(t, ctx), style: Box().Width(StandardComponentSize.ButtonWidth_Default - 24f - 4f));
            b2.ColorSwatch(color, style: Box().Height(StandardComponentSize.ButtonHeight_Default).Width(StandardComponentSize.ButtonHeight_Default));
        }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    private static void Open(Pawn pawn, IEditorContext ctx)
    {
        var original = pawn.story.HairColor;
        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, original,
            c => AppearanceUtility.TrySetHairColor(c, pawn), AppearanceUtility.GetHairColorsFor(pawn), "Hair color",
            onPreview: c => AppearanceUtility.TrySetHairColor(c, pawn),
            onRevert: () => AppearanceUtility.TrySetHairColor(original, pawn)));
    }
}
