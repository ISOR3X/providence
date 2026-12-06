using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Providence;

// The objects that have no arrangement to speak of: their sections stacked, each under its heading.

public class MapGeneralTab() : TabWorker<Map>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<MapSection_Weather>("Weather");
        b.Group<MapSection_Conditions>("Conditions");
        b.Group<MapSection_Incidents>("Incidents");
        b.Group<MapSection_Resources>("Resources");
    }
}

public class MapLinksTab() : TabWorker<Map>("links", "Links", 100)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<MapSection_Pawns>("Pawns");
    }
}

public class WorldGeneralTab() : TabWorker<World>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<WorldSection_Factions>("Factions");
        b.Group<WorldSection_Pawns>("World pawns");
        b.Group<WorldSection_Sites>("Settlements and sites");
        b.Group<WorldSection_Conditions>("Conditions");
    }
}

public class GameGeneralTab() : TabWorker<Game>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<GameSection_Colonists>("Player pawns");
    }
}

public class GameLinksTab() : TabWorker<Game>("links", "Links", 100)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<GameSection_Maps>("Maps");
        b.Group<GameSection_Worlds>("Worlds");
    }
}

public class FactionGeneralTab() : TabWorker<Faction>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<FactionSection_Pawns>("Pawns");
    }
}

public class FactionRelationsTab() : TabWorker<Faction>("relations", "Relations", 90)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<FactionSection_Relations>("Relations");
    }
}
