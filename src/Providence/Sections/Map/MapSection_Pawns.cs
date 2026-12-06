using Verse;

namespace Providence;

internal class MapSection_Pawns() : SectionWorker_Links<Map, Pawn>("Pawns")
{
    protected override IEnumerable<Pawn> GetLinks(Map m)
    {
        return m.mapPawns.AllHumanlike;
    }
}