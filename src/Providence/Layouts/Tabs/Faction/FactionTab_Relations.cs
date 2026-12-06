using RimWorld;

namespace Providence;

/// <summary>A faction's standing with the others.</summary>
public class FactionTab_Relations() : TabWorker<Faction>("relations", "Relations", 90)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<FactionSection_Relations>("Relations");
    }
}
