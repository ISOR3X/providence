using Verse;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The thing sections drawn inline for one thing, as under a table of gear: the same sections the thing's own page
///     has, so editing it here and there is the same code. Which of them, and in what order, is picked by hand in
///     <see cref="Draw" />; one that is not listed only shows on the thing's page.
/// </summary>
public static class ThingPanel
{
    private static readonly Style PanelStyle = Row(GenUI.GapLabel);

    private static readonly Style GridStyle = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.AutoFit(240f))
        .AlignContent(TaffyAlignContent.Start).Flex1();

    public static void Draw(UIBranch b, Thing thing, IEditorContext ctx)
    {
        var sections = SectionWorker.For(thing).OfType<ThingSection>().ToList();
        var scope = new LayoutScope(thing, ctx, SectionCategory.General, sections);

        LayoutBranch.Root(b, scope).Region(b2 =>
        {
            b2.Section<ThingSection_Preview>();

            // Only the sections that have no label of their own get a heading: the others are one labeled row.
            b2.Region(b3 =>
            {
                b3.Section<ThingSection_HitPoints>();
                b3.Section<ThingSection_Quality>();
                b3.Section<ThingSection_Material>();
                b3.Section<ThingSection_StackCount>();
                b3.Section<ThingSection_Style>();
                b3.Section<ThingSection_Tainted>();
            }, GridStyle);
        }, PanelStyle);
    }
}
