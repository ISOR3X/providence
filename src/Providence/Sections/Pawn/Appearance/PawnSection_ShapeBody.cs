using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

public class PawnSection_ShapeBody() : SectionWorker<Pawn>("Body", SectionCategory.Appearance)
{
    public override bool ShowFor(object obj) => obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var currentBody = t.story.bodyType;
        var bodies = DefDatabase<BodyTypeDef>.AllDefsListForReading;
        // .Where(d => AppearanceUtility.CanUseBodyType(d, t)).ToList();

        b.Carousel(bodies,
            (cell, def) => cell.Div(draw: r =>
            {
                // y offset compensates for the off-centered body textures.
                using (new GUIColor(t.story.SkinColor))
                    Widgets.DrawTextureFitted(r with { y = r.y - 8f }, AppearanceUtility.BodyTypes[def], 1.6f);
            }, style: Box().WidthFull().HeightFull()),
            itemWidth: 64f, maxItemsVisibleAtOnce: 3,
            itemKey: d => d.defName,
            selected: bodies.IndexOf(currentBody),
            onSelect: i => AppearanceUtility.TrySetBodyType(bodies[i], t),
            onHover: (r, def) => TooltipHandler.TipRegion(r, def.ReadableDefName()),

            style: Box().Height(96f));
    }
}
