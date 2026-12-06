using Verse;

namespace Providence;

/// <summary>The game's player pawns.</summary>
public class GameTab_General() : TabWorker<Game>("general", "General")
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<GameSection_Colonists>("Player pawns");
    }
}
