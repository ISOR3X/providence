using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;

namespace Providence;

public abstract class SectionWorker_Links<T, K>(string header) : SectionWorker<T>(header, SectionCategory.Links) where T : class where K : class
{
    protected abstract IEnumerable<K> GetLinks(T t);

    public override void DrawSectionContents(UIBranch b, T t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            foreach (var k in GetLinks(t)) b2.Hyperlink(k, _ => ctx.Navigate(k));
        }, style: new Style { display = Void.Native.TaffyDisplay.Flex, flexDirection = Void.Native.TaffyFlexDirection.Column });
    }
}
class GameSection_Maps() : SectionWorker_Links<Game, Map>("Maps")
{
    protected override IEnumerable<Map> GetLinks(Game g) => g.Maps;
}

class GameSection_Worlds() : SectionWorker_Links<Game, World>("Worlds")
{
    protected override IEnumerable<World> GetLinks(Game g) => [g.World];
}

class MapSection_Pawns() : SectionWorker_Links<Map, Pawn>("Pawns")
{
    protected override IEnumerable<Pawn> GetLinks(Map m) => m.mapPawns.AllHumanlike;
}

class WorldSection_Pawns() : SectionWorker_Links<World, Pawn>("World pawns")
{
    protected override IEnumerable<Pawn> GetLinks(World w) => w.worldPawns.AllPawnsAliveOrDead;
}

class WorldSection_Factions() : SectionWorker_Links<World, Faction>("Factions")
{
    protected override IEnumerable<Faction> GetLinks(World w) => w.factionManager.AllFactions;
}

class PawnSection_Inventory() : SectionWorker_Links<Pawn, Thing>("Inventory")
{
    public override bool ShowFor(object obj) => obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    protected override IEnumerable<Thing> GetLinks(Pawn p) => p.inventory?.innerContainer ?? [];
}

class PawnSection_Equipment() : SectionWorker_Links<Pawn, Thing>("Equipment")
{
    public override bool ShowFor(object obj) => obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    protected override IEnumerable<Thing> GetLinks(Pawn p) => p.equipment?.AllEquipmentListForReading ?? [];
}

class PawnSection_Apparel() : SectionWorker_Links<Pawn, Thing>("Apparel")
{
    public override bool ShowFor(object obj) => obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    protected override IEnumerable<Thing> GetLinks(Pawn p) => p.apparel?.WornApparel ?? [];
}
