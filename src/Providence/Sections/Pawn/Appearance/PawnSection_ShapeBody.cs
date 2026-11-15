using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using static Void.Styles;

public class PawnSection_ShapeBody() : SectionWorker<Pawn>("Body", SectionCategory.Appearance)
{
    public override int Order => 20;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var currentBody = t.story.bodyType;
        var bodies = DefDatabase<BodyTypeDef>.AllDefsListForReading
            .Where(d => AppearanceUtility.CanUseBodyType(d, t)).ToList();

        b.Carousel(bodies,
            (cell, def) => cell.Div(draw: r =>
            {
                // y offset compensates for the off-centered body textures.
                using (new GUIColor(t.story.SkinColor))
                {
                    Widgets.DrawTextureFitted(r with { y = r.y - 8f }, AppearanceUtility.BodyTypes[def], 1.6f);
                }
            }, style: Box().WidthFull().HeightFull()),
            64f, null,
            d => d.defName,
            bodies.IndexOf(currentBody),
            i => AppearanceUtility.TrySetBodyType(bodies[i], t),
            onHover: (r, def) => TooltipHandler.TipRegion(r, def.ReadableDefName()),
            block: true, style: Box().Height(96f));
    }
}