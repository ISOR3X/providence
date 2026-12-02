using Verse;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Arranges the sections of a pawn tab by hand, on a <see cref="LayoutBranch" />. Headings get no extra
///     top margin when placed by hand, so spacing between sections comes from the tab's gap.
///     <para>
///         A tab not handled below is stacked. The sections of mods go into <see cref="Slots" />, or at the bottom of
///         their tab.
///     </para>
/// </summary>
public class PawnLayout : ObjectLayout<Pawn>
{
    /// <summary>Where sections of mods can go on a pawn.</summary>
    public static class Slots
    {
        /// <summary>
        ///     The grid of small labeled widgets (sex, life stage, ...) on the General tab; a section there is one cell.
        /// </summary>
        public static readonly Slot<Pawn> Identity = new("providence.pawn.identity", SectionCategory.General);
    }

    private static readonly Style InfoStyle = Row(GenUI.GapLabel);

    private static readonly Style BasicStyle = Grid().GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr());

    private static readonly Style AgeStyle = AutoFit(240f).ItemsStart().AlignContent(TaffyAlignContent.Start);
    private static readonly Style IdentityStyle = AutoFit(340f);
    private static readonly Style FactionStyle = AutoFit(240f);
    private static readonly Style StackStyle = Column(GenUI.GapTiny);
    private static readonly Style CenteredStyle = Box().ItemsCenter();

    /// <summary>Two columns of equal width.</summary>
    private static readonly Style TwoColumns = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr());

    /// <summary>Two columns that each stack a heading over a section, by flowing the grid down the columns.</summary>
    private static readonly Style HeadingOverSection = Grid(GenUI.GapTiny)
        .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr())
        .GridFlow(TaffyGridAutoFlow.Column)
        .GridRows(TrackSizingFunction.AutoTrack(), TrackSizingFunction.AutoTrack());

    /// <summary>As many columns of at least <paramref name="min" /> as fit.</summary>
    private static Style AutoFit(float min)
    {
        return Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(min));
    }

    protected override Action<LayoutBranch>? Arrange(SectionCategory category, Pawn pawn)
    {
        if (category == SectionCategory.General) return General;
        if (category == SectionCategory.Appearance) return Appearance;
        if (category == SectionCategory.Health) return Health;
        if (category == SectionCategory.Gear) return Gear;
        return null;
    }

    private static void General(LayoutBranch b)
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
            b2.Slot(Slots.Identity);
        }, IdentityStyle);

        b.Group<PawnSection_Genes>("Genes");

        // Each column is a heading over its section.
        b.Region(b2 =>
        {
            b2.Group<PawnSection_Traits>("Traits");
            b2.Group<PawnSection_Abilities>("Abilities");
        }, HeadingOverSection);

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
        }, TwoColumns);
    }

    private static void Appearance(LayoutBranch b)
    {
        b.Region(b2 =>
        {
            b2.Group<PawnSection_ShapeHead>("Head", CenteredStyle);
            b2.Group<PawnSection_ShapeBody>("Body", CenteredStyle);
        }, HeadingOverSection);

        b.Group("Color", b2 =>
        {
            b2.Section<PawnSection_SkinColor>();
            b2.Section<PawnSection_HairColor>();
        }, TwoColumns);

        b.Region(b2 =>
        {
            b2.Group<PawnSection_Hair>("Hair");
            b2.Group<PawnSection_Beard>("Beard");
        }, HeadingOverSection);

        b.Region(b2 =>
        {
            b2.Group<PawnSection_TattooFace>("Tattoo, face");
            b2.Group<PawnSection_TattooBody>("Tattoo, body");
        }, HeadingOverSection);
    }

    private static void Health(LayoutBranch b)
    {
        b.Group<PawnSection_Hediffs>("Hediffs");
    }

    private static void Gear(LayoutBranch b)
    {
        b.Group<PawnSection_Apparel>("Apparel");
        b.Group<PawnSection_Equipment>("Equipment");
        b.Group<PawnSection_Inventory>("Inventory");
    }
}
