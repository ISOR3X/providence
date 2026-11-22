using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A hediff's page: the sections in a grid of widgets. The body part section is left out: it is only for a hediff
///     that is not added yet (see <see cref="HediffPanel" />), and one that is added stays where it is.
/// </summary>
public class HediffLayout : ObjectLayout<Hediff>
{
    private static readonly Style GridStyle = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.AutoFit(300f)).Padding(GenUI.GapSmall);

    public override void DrawCategory(UIBranch b, LayoutScope scope)
    {
        b.Div(b2 =>
            {
                scope.Section<HediffSection_Stage>(b2, false);
                scope.Section<HediffSection_Severity>(b2, false);
                scope.Section<HediffSection_Immunity>(b2, false);
                scope.Section<HediffSection_Age>(b2, false);
                scope.Section<HediffSection_Tend>(b2, false);
                scope.Section<HediffSection_Permanent>(b2, false);
                scope.Section<HediffSection_Bleeding>(b2, false);
            }, style: GridStyle,
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); });
    }
}
