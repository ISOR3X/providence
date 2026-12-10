using Verse;

namespace Providence;

public class GameSection_Colonists() : PawnTableSection<Game>("Player pawns")
{
    // On the Create character page the colony does not exist yet: its pawns are the ones being set up there.
    protected override IEnumerable<Pawn> Pawns(Game source)
    {
        return source.InitData != null
            ? ExplorerGroup.StartingPawns(source)
            : source.World.PlayerPawnsForStoryteller;
    }

    protected override (string Header, Func<Pawn, string> Text) StatusColumn(Game source)
    {
        return source.InitData != null
            ? ("Category", p => PawnPlacement.IsSelected(p) == false ? "Left behind" : "Selected")
            : base.StatusColumn(source);
    }
}
