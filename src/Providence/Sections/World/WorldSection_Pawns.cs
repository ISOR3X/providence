using RimWorld.Planet;
using Verse;

namespace Providence;

public class WorldSection_Pawns() : PawnTableSection<World>("World pawns")
{
    protected override IEnumerable<Pawn> Pawns(World w)
    {
        return w.worldPawns.AllPawnsAliveOrDead;
    }
}