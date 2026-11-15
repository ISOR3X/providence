using Providence;
using Providence.Components;
using Verse;
using Void;
using static Void.Styles;

public class PawnSection_ShapeHead() : SectionWorker<Pawn>("Head", SectionCategory.Appearance)
{
    public override int Order => 10;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var currentHead = t.story.headType;
        var heads = DefDatabase<HeadTypeDef>.AllDefsListForReading
            .Where(d => AppearanceUtility.CanUseHeadType(d, t)).ToList();

        b.Carousel(heads,
            (cell, def) => cell.Div(draw: r =>
            {
                using (new GUIColor(t.story.SkinColor))
                {
                    Widgets.DrawTextureFitted(r,
                        def.GetGraphic(t, t.story.SkinColor).MatSouth.mainTexture, 1.6f);
                }
            }, style: Box().WidthFull().HeightFull()),
            64f, null,
            d => d.defName,
            heads.IndexOf(currentHead),
            i => AppearanceUtility.TrySetHeadType(heads[i], t),
            onHover: (r, def) => TooltipHandler.TipRegion(r, def.ReadableDefName()),
            block: true, style: Box().Height(96f));
    }
}