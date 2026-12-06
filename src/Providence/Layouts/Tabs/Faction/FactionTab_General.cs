using RimWorld;

namespace Providence;

/// <summary>A faction's pawns.</summary>
public class FactionTab_General() : TabWorker<Faction>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<FactionSection_Pawns>("Pawns");
    }
}
