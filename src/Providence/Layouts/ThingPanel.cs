using Verse;
using Void;
using Void.Components;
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
    /// <param name="countRow">Draws in the place of the stack count, for a caller that asks how many itself.</param>
    public static void Draw(UIBranch b, Thing thing, IEditorContext ctx, Action<UIBranch>? countRow = null)
    {
        var sections = SectionWorker.For(thing).OfType<ThingSection>().ToList();
        var scope = new LayoutScope(thing, ctx, SectionCategory.General, sections);

        b.Div(b2 =>
        {
            scope.Section<ThingSection_Preview>(b2);

            // Only the sections that have no label of their own get a heading: the others are one labeled row.
            b2.Div(b3 =>
            {
                scope.Section<ThingSection_HitPoints>(b3);
                scope.Section<ThingSection_Quality>(b3);
                scope.Section<ThingSection_Material>(b3);
                if (countRow != null) countRow(b3);
                else scope.Section<ThingSection_StackCount>(b3);
                scope.Section<ThingSection_Style>(b3);
                scope.Section<ThingSection_Tainted>(b3);
            }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
                .GridCols(TrackSizingFunction.AutoFit(240f))
                .AlignContent(TaffyAlignContent.Start).Flex1());
        }, style: Row(GenUI.GapLabel));
    }
}