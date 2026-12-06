using Verse;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The General tab of a pawn: who they are, what they can do, who they belong to. Mods add to it through
///     <see cref="Identity" />, or at its bottom. Headings get no extra top margin when placed by hand, so spacing
///     between sections comes from the tab's gap.
/// </summary>
public class PawnGeneralTab() : TabWorker<Pawn>("general", "General")
{
    /// <summary>
    ///     The grid of small labeled widgets (sex, life stage, ...); a section there is one cell.
    /// </summary>
    public static readonly Slot<Pawn> Identity = new("providence.pawn.identity");

    private static readonly Style InfoStyle = Row(GenUI.GapLabel);

    private static readonly Style BasicStyle = Grid().GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr());

    private static readonly Style AgeStyle = LayoutStyles.AutoFit(240f).ItemsStart()
        .AlignContent(TaffyAlignContent.Start);

    private static readonly Style IdentityStyle = LayoutStyles.AutoFit(340f);
    private static readonly Style FactionStyle = LayoutStyles.AutoFit(240f);
    private static readonly Style StackStyle = Column(GenUI.GapTiny);

    protected override void Describe(LayoutContainer b)
    {
        b.Group("Info", b2 =>
        {
            b2.Section<PawnSection_Preview>();
            b2.Section<PawnSection_Info>();
        }, InfoStyle);

        b.Group("Basic", b2 =>
        {
            b2.Section<PawnSection_Name>();
            b2.Region(b3 =>
            {
                b3.Section<PawnSection_Age>();
                b3.Section<PawnSection_Backstory>();
            }, AgeStyle);
        }, BasicStyle);

        b.Group("Identity", b2 =>
        {
            b2.Section<PawnSection_Xenotype>();
            b2.Section<PawnSection_Sex>();
            b2.Section<PawnSection_Lifestage>();
            b2.Section<PawnSection_FavColor>();
            b2.Slot(Identity);
        }, IdentityStyle);

        b.Group<PawnSection_Genes>("Genes");

        // Each column is a heading over its section.
        b.Region(b2 =>
        {
            b2.Group<PawnSection_Traits>("Traits");
            b2.Group<PawnSection_Abilities>("Abilities");
        }, LayoutStyles.HeadingOverSection);

        b.Group<PawnSection_Skills>("Skills");

        b.Group("Relations", b2 =>
        {
            b2.Region(b3 =>
            {
                b3.Section<PawnSection_Faction>();
                b3.Region(b4 =>
                {
                    b4.Section<PawnSection_EmpireTitle>();
                    b4.Section<PawnSection_EmpireHonor>();
                }, StackStyle);
            }, FactionStyle);
            b2.Region(b3 =>
            {
                b3.Section<PawnSection_Ideology>();
                b3.Section<PawnSection_IdeologyCertainty>();
                b3.Section<PawnSection_IdeologyRole>();
            }, StackStyle);
        }, LayoutStyles.TwoColumns);
    }
}
