using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     A pawn's favorite color is one of the <see cref="ColorDef" />s (the misc and ideology ones), not a free color,
///     so it is picked from a grid of those and filtered by kind.
/// </summary>
public class PawnSection_FavColor() : SectionWorker<Pawn>("Favorite color", SectionCategory.General)
{
    public override int Order => 160;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story.favoriteColor: not null } p && ModsConfig.IdeologyActive &&
               !p.DevelopmentalStage.Baby();
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var color = t.story.favoriteColor;
        b.LabeledWidget("Favorite color", b2 =>
        {
            b2.Button("Change...", onClick: _ => OpenGrid(t, ctx), style: Box().Width(StandardComponentSize.ButtonWidth_Default - 24f - 4f));
            b2.ColorSwatch(color.color);
        }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    private static void OpenGrid(Pawn pawn, IEditorContext ctx)
    {
        var colors = DefDatabase<ColorDef>.AllDefsListForReading
            .Where(c => c.colorType is ColorType.Misc or ColorType.Ideo).OrderBy(c => c.displayOrder).ToList();

        Find.WindowStack.Add(new Window_Grid<ColorDef>(colors,
            (r, c) => Widgets.DrawRectFast(r.ContractedBy(GenUI.GapSmall), c.color),
            ctx.Window,
            "Favorite color",
            filters:
            [
                new RowFilter_Property<ColorDef>("Kind", c => c.colorType.ToString()),
                new RowFilter_DefContentSource<ColorDef>()
            ],
            searchText: CrumbInfo.Label,
            current: () => pawn.story.favoriteColor,
            detailsSlot: (b, current, selected) => b.Div(labels =>
            {
                labels.Text($"Current: {(current != null ? CrumbInfo.Label(current) : "None")}"
                    .Colorize(ColoredText.SubtleGrayColor));
                labels.Text($"New: {(selected != null ? CrumbInfo.Label(selected) : "None")}");
            }, style: Column().SelfEnd().Width(200f).MarginTop(GenUI.GapSmall)),
            onRowHover: (r, c) => TooltipHandler.TipRegion(r, CrumbInfo.Label(c)),
            onApply: c => pawn.story.favoriteColor = c,
            cellSize: 48));
    }
}
