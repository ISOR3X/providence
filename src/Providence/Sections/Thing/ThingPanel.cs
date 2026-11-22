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
    public static void Draw(UIBranch b, Thing thing, IEditorContext ctx)
    {
        var sections = SectionWorker.For(thing).OfType<ThingSection>().ToList();
        var scope = new LayoutScope(thing, ctx, SectionCategory.General, sections);

        // Only the sections that have no label of their own get a heading: the others are one labeled row.
        b.Div(b2 =>
        {
            scope.Section<ThingSection_HitPoints>(b2, false);
            scope.Section<ThingSection_Quality>(b2, false);
            scope.Section<ThingSection_Material>(b2, false);
            scope.Section<ThingSection_StackCount>(b2, false);
            scope.Section<ThingSection_Style>(b2, false);
            scope.Section<ThingSection_Tainted>(b2, false);
            // scope.Section<ThingSection_Color>(b2);
            // scope.Section<ThingSection_Persona>(b2);
        }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
            .GridCols(TrackSizingFunction.AutoFit(300f)).Padding(GenUI.GapSmall));
    }
}