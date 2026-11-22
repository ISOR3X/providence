using RimWorld;
using Verse;

namespace Providence;

/// <summary>Every pawn of the faction, wherever it is: on a map, in a caravan or among the world pawns.</summary>
public class FactionSection_Pawns() : PawnTableSection<Faction>("Pawns", SectionCategory.General)
{
    protected override bool ShowFactionColumn => false;

    protected override IEnumerable<Pawn> Pawns(Faction f)
    {
        return PawnsFinder.All_AliveOrDead.Where(p => p.Faction == f);
    }
}