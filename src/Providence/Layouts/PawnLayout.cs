using Providence.Components;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Arranges the sections of a pawn tab by hand. For now every tab places its sections one under the other, in the
///     order the default stack would use; rearrange from here. Headings get no extra top margin when placed by hand, so spacing
///     between sections comes from the tab's gap.
///     <para>
///         A tab not handled below, and anything a layout leaves out (a section added by a mod, say), is drawn by
///         <see cref="LayoutScope.DrawUnplaced" /> under the rest.
///     </para>
/// </summary>
public class PawnLayout : ObjectLayout<Pawn>
{
    private static readonly Style WidgetGrid =
        Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(240f));

    protected override void DrawCategory(UIBranch b, LayoutScope scope, Pawn pawn)
    {
        if (scope.Category == SectionCategory.General) DrawGeneral(b, scope);
        else if (scope.Category == SectionCategory.Appearance) DrawAppearance(b, scope);
        else if (scope.Category == SectionCategory.Gear) DrawGear(b, scope);

        // scope.DrawUnplaced(b);
    }

    private static void DrawGeneral(UIBranch b, LayoutScope scope)
    {
        b.Heading("Basic", true);
        b.Div(b2 =>
        {
            b2.Div(b3 => { scope.Section<PawnSection_Name>(b3, false); }, style: Column(GenUI.GapTiny).Flex1());
            b2.Div(b3 =>
                {
                    scope.Section<PawnSection_Age>(b3, false);
                    scope.Section<PawnSection_Backstory>(b3, false);
                },
                style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(240f)).ItemsStart()
                    .AlignContent(TaffyAlignContent.Start));
        }, style: Grid().GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr()));

        b.Heading("Identity");
        b.Div(b2 =>
        {
            scope.Section<PawnSection_Xenotype>(b2, false);
            scope.Section<PawnSection_Sex>(b2, false);
            scope.Section<PawnSection_Lifestage>(b2, false);
            scope.Section<PawnSection_FavColor>(b2, false);
        }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(340f)));

        b.Div(b2 =>
            {
                b2.Heading("Traits");
                scope.Section<PawnSection_Traits>(b2, false);
                b2.Heading("Abilities");
                scope.Section<PawnSection_Abilities>(b2, false);
            },
            style: Grid().GapX(GenUI.GapSmall).GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr())
                .GridFlow(TaffyGridAutoFlow.Column)
                .GridRows(TrackSizingFunction.AutoTrack(), TrackSizingFunction.AutoTrack()));

        b.Heading("Skills");
        scope.Section<PawnSection_Skills>(b, false);

        b.Heading("Relations");
        b.Div(b2 =>
            {
                b2.Div(b3 =>
                {
                    scope.Section<PawnSection_Faction>(b3, false);
                    b3.Div(b4 =>
                    {
                        scope.Section<PawnSection_EmpireTitle>(b4, false);
                        scope.Section<PawnSection_EmpireHonor>(b4, false);
                    }, style: Column(GenUI.GapTiny));
                }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(240f)));
                b2.Div(b3 =>
                {
                    scope.Section<PawnSection_Ideology>(b3, false);
                    scope.Section<PawnSection_IdeologyCertainty>(b3, false);
                    scope.Section<PawnSection_IdeologyRole>(b3, false);
                }, style: Column(GenUI.GapTiny));
            },
            style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
                .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr()));
    }

    private static void DrawAppearance(UIBranch b, LayoutScope scope)
    {
        b.Div(b2 =>
        {
            b2.Heading("Head");
            scope.Section<PawnSection_ShapeHead>(b2, false, style: Box().ItemsCenter());
            b2.Heading("Body");
            scope.Section<PawnSection_ShapeBody>(b2, false, style: Box().ItemsCenter());
        }, style: Grid(GenUI.GapTiny).GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr())
            .GridFlow(TaffyGridAutoFlow.Column)
            .GridRows(TrackSizingFunction.AutoTrack(), TrackSizingFunction.AutoTrack()));

        b.Heading("Color");
        b.Div(b2 =>
        {
            scope.Section<PawnSection_SkinColor>(b2, false);
            scope.Section<PawnSection_HairColor>(b2, false);
        }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
            .GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr()));
        
        b.Div(b2 =>
        {
            b.Heading("Hair");
            scope.Section<PawnSection_Hair>(b2, false);
            b.Heading("Beard");
            scope.Section<PawnSection_Beard>(b2, false);
        }, style: Grid(GenUI.GapTiny).GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr())
            .GridFlow(TaffyGridAutoFlow.Column)
            .GridRows(TrackSizingFunction.AutoTrack(), TrackSizingFunction.AutoTrack()));
        
        b.Div(b2 =>
        {
            b.Heading("Tattoo, face");
            scope.Section<PawnSection_TattooFace>(b2, false);
            b.Heading("Tattoo, body");
            scope.Section<PawnSection_TattooBody>(b2, false);
        }, style: Grid(GenUI.GapTiny).GridCols(TrackSizingFunction.Fr(), TrackSizingFunction.Fr())
            .GridFlow(TaffyGridAutoFlow.Column)
            .GridRows(TrackSizingFunction.AutoTrack(), TrackSizingFunction.AutoTrack()));
    }

    private static void DrawGear(UIBranch b, LayoutScope scope)
    {
        b.Heading("Apparel", true);
        scope.Section<PawnSection_Apparel>(b, false);
        b.Heading("Equipment");
        scope.Section<PawnSection_Equipment>(b, false);
        b.Heading("Inventory");
        scope.Section<PawnSection_Inventory>(b, false);
    }
}