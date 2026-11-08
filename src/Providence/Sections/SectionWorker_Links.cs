using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Void;

namespace Providence;

public abstract class SectionWorker_Links<T, K>(string header)
    : SectionWorker<T>(header, SectionCategory.Links) where T : class where K : class
{
    protected abstract IEnumerable<K> GetLinks(T t);

    public override void DrawSectionContents(UIBranch b, T t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            foreach (var k in GetLinks(t)) b2.Hyperlink(k, _ => ctx.Navigate(k));
        }, style: Styles.Column());
    }
}

internal class GameSection_Maps() : SectionWorker_Links<Game, Map>("Maps")
{
    protected override IEnumerable<Map> GetLinks(Game g)
    {
        return g.Maps;
    }
}

internal class GameSection_Worlds() : SectionWorker_Links<Game, World>("Worlds")
{
    protected override IEnumerable<World> GetLinks(Game g)
    {
        return [g.World];
    }
}

internal class MapSection_Pawns() : SectionWorker_Links<Map, Pawn>("Pawns")
{
    protected override IEnumerable<Pawn> GetLinks(Map m)
    {
        return m.mapPawns.AllHumanlike;
    }
}

internal class WorldSection_Pawns() : SectionWorker_Links<World, Pawn>("World pawns")
{
    protected override IEnumerable<Pawn> GetLinks(World w)
    {
        return w.worldPawns.AllPawnsAliveOrDead;
    }
}

internal class WorldSection_Factions() : SectionWorker_Links<World, Faction>("Factions")
{
    protected override IEnumerable<Faction> GetLinks(World w)
    {
        return w.factionManager.AllFactions;
    }
}

internal class PawnSection_Inventory() : SectionWorker_Links<Pawn, Thing>("Inventory")
{
    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    }

    protected override IEnumerable<Thing> GetLinks(Pawn p)
    {
        return p.inventory?.innerContainer ?? [];
    }
}

internal class PawnSection_Equipment() : SectionWorker_Links<Pawn, Thing>("Equipment")
{
    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    }

    protected override IEnumerable<Thing> GetLinks(Pawn p)
    {
        return p.equipment?.AllEquipmentListForReading ?? [];
    }
}

internal class PawnSection_Apparel() : SectionWorker_Links<Pawn, Thing>("Apparel")
{
    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    }

    protected override IEnumerable<Thing> GetLinks(Pawn p)
    {
        return p.apparel?.WornApparel ?? [];
    }
}