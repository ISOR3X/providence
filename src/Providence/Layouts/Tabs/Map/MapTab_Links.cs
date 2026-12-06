using Verse;

namespace Providence;

/// <summary>Links from a map to what is on it.</summary>
public class MapTab_Links() : TabWorker<Map>("links", "Links", 100)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<MapSection_Pawns>("Pawns");
    }
}
