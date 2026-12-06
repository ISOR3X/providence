using Verse;

namespace Providence;

/// <summary>What a pawn wears, wields and carries.</summary>
public class PawnTab_Gear() : TabWorker<Pawn>("gear", "Gear", 40)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<PawnSection_Apparel>("Apparel");
        b.Group<PawnSection_Equipment>("Equipment");
        b.Group<PawnSection_Inventory>("Inventory");
    }
}
