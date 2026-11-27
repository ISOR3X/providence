using RimWorld.Planet;
using Verse;

namespace Providence;

public class GameSection_Colonists(): PawnTableSection<Game>("Player pawns", SectionCategory.General)
{
    protected override IEnumerable<Pawn> Pawns(Game source)
    {
        return source.World.PlayerPawnsForStoryteller;
    }
}