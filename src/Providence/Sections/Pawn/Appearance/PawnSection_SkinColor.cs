using Providence;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;

public class PawnSection_SkinColor() : SectionWorker<Pawn>("Skin color")
{
    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    protected override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var color = t.story.SkinColor;
        b.LabeledColorPicker("Skin color", color, _ => Open(t, ctx));
    }

    /// <summary>
    ///     Previewing only overrides the color, so that cancelling puts back exactly what was there; the melanin gene is
    ///     only swapped on Apply.
    /// </summary>
    private static void Open(Pawn pawn, IEditorContext ctx)
    {
        var originalColor = pawn.story.SkinColor;
        var originalOverride = pawn.story.skinColorOverride;

        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, originalColor, c =>
            {
                pawn.story.skinColorOverride = originalOverride;
                PawnAppearance.TrySetSkinColor(c, pawn);
            },
            PawnAppearance.GetSkinColorsFor(pawn), "Skin color",
            c => SetOverride(pawn, c),
            () => SetOverride(pawn, originalOverride)));
    }

    private static void SetOverride(Pawn pawn, Color? color)
    {
        pawn.story.skinColorOverride = color;
        pawn.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(pawn);
    }
}