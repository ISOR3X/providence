using RimWorld.Planet;

namespace Providence;

/// <summary>The world's factions, pawns, sites and conditions, stacked each under its heading.</summary>
public class WorldTab_General() : TabWorker<World>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<WorldSection_Factions>("Factions");
        b.Group<WorldSection_Pawns>("World pawns");
        b.Group<WorldSection_Sites>("Settlements and sites");
        b.Group<WorldSection_Conditions>("Conditions");
    }
}
