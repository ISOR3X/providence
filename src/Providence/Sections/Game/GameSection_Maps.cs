using Verse;

namespace Providence;

public class GameSection_Maps() : SectionWorker_Links<Game, Map>("Maps")
{
    protected override IEnumerable<Map> GetLinks(Game g)
    {
        return g.Maps;
    }
}