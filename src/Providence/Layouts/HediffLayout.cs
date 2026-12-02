using Verse;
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

    /// <summary>Two columns of equal width.</summary>
    private static readonly Style TwoColumns = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr());

    /// <summary>As many columns as fit.</summary>
    private static readonly Style AutoFit = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.AutoFit(240f));

    protected override Action<LayoutBranch>? Arrange(SectionCategory category, Hediff target)
    {
        if (category == SectionCategory.General) return General;
        return null;
    }

    private static void General(LayoutBranch b)
    {
        b.Group<HediffSection_Info>("Info");

        b.Group("Stage", b2 =>
        {
            b2.Section<HediffSection_Stage>();
            b2.Section<HediffSection_Severity>();
        }, AutoFit);

        b.Group("Duration", b2 =>
        {
            b2.Section<HediffSection_Age>();
            b2.Section<HediffSection_Permanent>();
        }, AutoFit);

        b.Group("Recovery", b2 =>
        {
            b2.Section<HediffSection_Immunity>();
            b2.Section<HediffSection_Tended>();
            b2.Section<HediffSection_TendQuality>();
            b2.Section<HediffSection_Bleeding>();
        }, TwoColumns);
    }
}
