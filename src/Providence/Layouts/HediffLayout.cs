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
    /// <summary>Where sections of mods can go on a hediff.</summary>
    public static class Slots
    {
        /// <summary>The grid of widgets, after the built in ones; a section there is one cell.</summary>
        public static readonly Slot<Hediff> Stats = new("providence.hediff.stats", SectionCategory.Health);
    }

    private static readonly LayoutNode General = LayoutBuilder.Build(b =>
    {
        b.Group<HediffSection_Info>("Info");
        
        b.Group("Stage", b2 =>
        {
            b2.Sec<HediffSection_Stage>();
            b2.Sec<HediffSection_Severity>();
        }, style: AutoFit(240f));

        b.Group("Duration", b2 =>
        {
            b2.Sec<HediffSection_Age>();
            b2.Sec<HediffSection_Permanent>();
        }, style: AutoFit(240f));

        b.Group("Recovery", b2 =>
        {
            b2.Sec<HediffSection_Immunity>();
            b2.Sec<HediffSection_Tended>();
            b2.Sec<HediffSection_TendQuality>();
            b2.Sec<HediffSection_Bleeding>();
        }, style: TwoColumns());
    });
    
    /// <summary>Two columns of equal width.</summary>
    private static Style TwoColumns()
    {
        return Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
            .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr());
    }


    /// <summary>As many columns of at least <paramref name="min" /> as fit.</summary>
    private static Style AutoFit(float min)
    {
        return Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(min));
    }

    protected override LayoutNode? Arrange(SectionCategory category, Hediff target)
    {
        if (category == SectionCategory.General) return General;
        return null;
    }
}