using Verse;
using Void;

namespace Providence;

/// <summary>
///     A hediff's page: the sections in a grid of widgets. The body part section is left out: it is only for a hediff
///     that is not added yet (see <see cref="HediffPanel" />), and one that is added stays where it is.
/// </summary>
public class HediffTab_General() : TabWorker<Hediff>("general", "General")
{
    /// <summary>The grid of widgets, after the built in ones; a section there is one cell.</summary>
    public static readonly Slot<Hediff> Stats = new("providence.hediff.stats");

    private static readonly Style AutoFit = LayoutStyles.AutoFit(240f);

    protected override void Describe(LayoutContainer b)
    {
        b.Group<HediffSection_Info>("Info");
        b.Group<HediffSection_Cheat>("Tweaks");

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
        }, LayoutStyles.TwoColumns);
    }
}