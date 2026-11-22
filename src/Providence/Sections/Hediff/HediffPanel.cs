using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The hediff sections drawn inline for one hediff: under the pawn's hediffs for one on the pawn, and in the add
///     picker for a draft (pass a <see cref="DraftContext" />). Which sections, and in what order, is picked by hand in
///     <see cref="Draw" />, as a draft has no age but a part to choose and a live one the other way around.
/// </summary>
public static class HediffPanel
{
    // The grid of widgets. A draft sits in the picker: no background, and room for about three rows so the picker
    // does not jump as the rows change from one hediff to the next.
    private static readonly Style LiveStyle = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.AutoFit(300f)).Padding(GenUI.GapSmall);

    private static readonly Style DraftStyle = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.AutoFit(300f)).Padding(GenUI.GapTiny)
        .MinHeight(HediffEditor.DraftMinHeight).AlignContent(TaffyAlignContent.Start);

    public static void Draw(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var live = !ctx.IsDraft;
        var scope = new LayoutScope(h, ctx, SectionCategory.Health,
            [.. SectionWorker.For(h).OfType<HediffSection>()]);

        b.Div(b2 =>
            {
                scope.Section<HediffSection_Stage>(b2, false);
                scope.Section<HediffSection_Severity>(b2, false);
                scope.Section<HediffSection_Immunity>(b2, false);
                if (live) scope.Section<HediffSection_Age>(b2, false);
                else scope.Section<HediffSection_Part>(b2, false);
                scope.Section<HediffSection_Tend>(b2, false);
                scope.Section<HediffSection_Permanent>(b2, false);
                if (live) scope.Section<HediffSection_Bleeding>(b2, false);
            },
            style: live ? LiveStyle : DraftStyle,
            draw: live ? r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); } : null);
    }
}
