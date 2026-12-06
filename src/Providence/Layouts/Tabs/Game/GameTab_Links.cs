using Verse;

namespace Providence;

/// <summary>Links from the game to its maps and worlds.</summary>
public class GameTab_Links() : TabWorker<Game>("links", "Links", 100)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<GameSection_Maps>("Maps");
        b.Group<GameSection_Worlds>("Worlds");
    }
}
