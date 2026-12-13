using Verse;

namespace Providence;

/// <summary>A pawn's hediffs.</summary>
public class PawnTab_Health() : TabWorker<Pawn>("health", "Health", 40)
{
    protected override void Describe(LayoutContainer b)
    {
        b.Group<PawnSection_Hediffs>("Hediffs");
    }
}