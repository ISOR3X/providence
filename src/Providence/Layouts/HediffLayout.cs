using Verse;
using Void;

namespace Providence;

/// <summary>
///     A hediff's page: the same sections as under the pawn's hediffs, in the same arrangement (<see cref="HediffPanel" />).
///     Stacked, a live hediff would get the body part section too, which is only for one not added yet.
/// </summary>
public class HediffLayout : ObjectLayout<Hediff>
{
    public override void DrawCategory(UIBranch b, LayoutScope scope)
    {
        HediffPanel.Draw(b, (Hediff)scope.Target, scope.Context);
    }
}
