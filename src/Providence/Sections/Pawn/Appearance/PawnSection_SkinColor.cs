using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_SkinColor() : SectionWorker<Pawn>("Skin color", SectionCategory.Appearance)
{
    public override int Order => 30;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var color = t.story.SkinColor;
        b.LabeledWidget("Skin color", b2 =>
        {
            b2.Button("Change...", onClick: _ => Open(t, ctx), style: Box().Width(StandardComponentSize.ButtonWidth_Default - 24f - 4f));
            b2.ColorSwatch(color, style: Box().Height(StandardComponentSize.ButtonHeight_Default).Width(StandardComponentSize.ButtonHeight_Default));
        }, labelWidth: StandardComponentSize.LabelSpacing_Large);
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
                AppearanceUtility.TrySetSkinColor(c, pawn);
            },
            AppearanceUtility.GetSkinColorsFor(pawn), "Skin color",
            onPreview: c => SetOverride(pawn, c),
            onRevert: () => SetOverride(pawn, originalOverride)));
    }

    private static void SetOverride(Pawn pawn, Color? color)
    {
        pawn.story.skinColorOverride = color;
        pawn.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(pawn);
    }
}
