using Verse;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Arranges the sections of a pawn tab by hand, with a <see cref="LayoutBuilder" />. A heading or container is only
///     drawn when a section under it applies to the pawn, so an animal does not get the labels of traits and the like.
///     Headings get no extra top margin when placed by hand, so spacing between sections comes from the tab's gap.
///     <para>
///         A tab not handled below, and anything a layout leaves out (a section added by a mod, say), is drawn by
///         <see cref="LayoutScope.DrawUnplaced" /> under the rest.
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

    private static readonly LayoutNode General = LayoutBuilder.Build(b =>
    {
        b.Group("Info", b2 =>
        {
            b2.Sec<PawnSection_Preview>();
            b2.Sec<PawnSection_Info>();
        }, style: Row(GenUI.GapLabel));
        b.Group("Basic", b2 =>
        {
            b2.Sec<PawnSection_Name>();
            b2.Div(b3 =>
            {
                b3.Sec<PawnSection_Age>();
                b3.Sec<PawnSection_Backstory>();
            }, style: AutoFit(240f).ItemsStart().AlignContent(TaffyAlignContent.Start));
        }, style: Grid().GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr()));

        b.Group("Identity", b2 =>
        {
            b2.Sec<PawnSection_Xenotype>();
            b2.Sec<PawnSection_Sex>();
            b2.Sec<PawnSection_Lifestage>();
            b2.Sec<PawnSection_FavColor>();
            b2.Slot(Slots.Identity);
        }, style: AutoFit(340f));
        
        b.Group<PawnSection_XenotypeAdv>("Genes");

        // Each column is a heading over its section.
        b.Div(b2 =>
        {
            b2.Group<PawnSection_Traits>("Traits");
            b2.Group<PawnSection_Abilities>("Abilities");
        }, style: HeadingOverSection());

        b.Group<PawnSection_Skills>("Skills");

        b.Group("Relations", b2 =>
        {
            b2.Div(b3 =>
            {
                b3.Sec<PawnSection_Faction>();
                b3.Div(b4 =>
                {
                    b4.Sec<PawnSection_EmpireTitle>();
                    b4.Sec<PawnSection_EmpireHonor>();
                }, style: Column(GenUI.GapTiny));
            }, style: AutoFit(240f));
            b2.Div(b3 =>
            {
                b3.Sec<PawnSection_Ideology>();
                b3.Sec<PawnSection_IdeologyCertainty>();
                b3.Sec<PawnSection_IdeologyRole>();
            }, style: Column(GenUI.GapTiny));
        }, style: TwoColumns());
    });

    private static readonly LayoutNode Appearance = LayoutBuilder.Build(b =>
    {
        b.Div(b2 =>
        {
            b2.Group<PawnSection_ShapeHead>("Head", Box().ItemsCenter());
            b2.Group<PawnSection_ShapeBody>("Body", Box().ItemsCenter());
        }, style: HeadingOverSection());

        b.Group("Color", b2 =>
        {
            b2.Sec<PawnSection_SkinColor>();
            b2.Sec<PawnSection_HairColor>();
        }, style: TwoColumns());

        b.Div(b2 =>
        {
            b2.Group<PawnSection_Hair>("Hair");
            b2.Group<PawnSection_Beard>("Beard");
        }, style: HeadingOverSection());

        b.Div(b2 =>
        {
            b2.Group<PawnSection_TattooFace>("Tattoo, face");
            b2.Group<PawnSection_TattooBody>("Tattoo, body");
        }, style: HeadingOverSection());
    });

    private static readonly LayoutNode Health = LayoutBuilder.Build(b => { b.Group<PawnSection_Hediffs>("Hediffs"); });

    private static readonly LayoutNode Gear = LayoutBuilder.Build(b =>
    {
        b.Group<PawnSection_Apparel>("Apparel");
        b.Group<PawnSection_Equipment>("Equipment");
        b.Group<PawnSection_Inventory>("Inventory");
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

    /// <summary>Two columns that each stack a heading over a section, by flowing the grid down the columns.</summary>
    private static Style HeadingOverSection()
    {
        return Grid(GenUI.GapTiny).GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr())
            .GridFlow(TaffyGridAutoFlow.Column)
            .GridRows(TrackSizingFunction.AutoTrack(), TrackSizingFunction.AutoTrack());
    }

    protected override LayoutNode? Arrange(SectionCategory category, Pawn pawn)
    {
        if (category == SectionCategory.General) return General;
        if (category == SectionCategory.Appearance) return Appearance;
        if (category == SectionCategory.Health) return Health;
        if (category == SectionCategory.Gear) return Gear;
        return null;
    }
}