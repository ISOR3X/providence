using Verse;

namespace Providence;

/// <summary>A map's weather, conditions, incidents and resources, stacked each under its heading.</summary>
public class MapTab_General() : TabWorker<Map>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<MapSection_Weather>("Weather");
        b.Group<MapSection_Conditions>("Conditions");
        b.Group<MapSection_Incidents>("Incidents");
        b.Group<MapSection_Resources>("Resources");
    }
}
