using RimWorld.Planet;
using Verse;

namespace Providence;

public class GameSection_Worlds() : SectionWorker_Links<Game, World>("Worlds")
{
    protected override IEnumerable<World> GetLinks(Game g)
    {
        return [g.World];
    }
}