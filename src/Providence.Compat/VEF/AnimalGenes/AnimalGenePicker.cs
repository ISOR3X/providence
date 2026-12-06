using Providence.Components;
using VEF.AnimalGenes;
using Verse;
using Void;
using Void.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence.Compat.VEF.AnimalGenes;

/// <summary>
///     The window that gives an animal a gene. Its rows are the gene families, not the genes: an animal has one gene of
///     a family and its rank is chosen for the instance, so the details under the table pick the rank, and Apply
///     gives the gene of that rank (in place of the animal's own of the family, if it has one).
/// </summary>
internal static class AnimalGenePicker
{
    public static void Open(CompAnimalGenes comp, IEditorContext ctx)
    {
        // The rank chosen for each family, kept while the window is open so going back to a family finds it as left.
        var chosen = new Dictionary<AnimalGeneFamilyTagDef, int>();

        Find.WindowStack.Add(new Window_Table<AnimalGeneFamilyTagDef>(
            [.. AnimalGeneKit.Families],
            [
                // The gene the animal has of the family, else the one it would be given.
                TableColumns.DrawnIcon<AnimalGeneFamilyTagDef>((r, f) =>
                    AnimalGeneKit.DrawIcon(r, AnimalGeneKit.Owned(comp, f) ?? GeneOf(f))),
                TableColumns.DefLabel<AnimalGeneFamilyTagDef>("Family", TableColumnWidth.Fill()),
                // new TableColumn<AnimalGeneFamilyTagDef>("Animal has", (cell, f) =>
                //     cell.Text(AnimalGeneKit.Owned(comp, f) is { } gene ? CrumbInfo.Label(gene) : "-",
                //         Box().TextColor(ColoredText.SubtleGrayColor)))
                // {
                //     Width = TableColumnWidth.Fill(3f),
                //     Align = TableCellAlign.Start,
                //     Sort = TableColumn<AnimalGeneFamilyTagDef>.ByText(f =>
                //         AnimalGeneKit.Owned(comp, f) is { } gene ? CrumbInfo.Label(gene) : "")
                // },
                TableColumn<AnimalGeneFamilyTagDef>.Text("Levels", f => AnimalGeneKit.Ladder(f).Count.ToString(),
                    TableColumnWidth.Fixed(70f), ColoredText.SubtleGrayColor, TableCellAlign.Center,
                    sortable: true),
                TableColumns.Source<AnimalGeneFamilyTagDef>(f => f, TableColumnWidth.Fill())
            ],
            ctx.Window,
            "Add animal gene",
            [
                new RowFilter_DefContentSource<AnimalGeneFamilyTagDef>(),
                new RowFilter_Property<AnimalGeneFamilyTagDef>("Kind",
                    f => AnimalGeneKit.Ladder(f).Any(g => g.isSpecialized) ? "Specialized" : "General"),
                new RowFilter_Toggle<AnimalGeneFamilyTagDef>("Only new",
                    f => AnimalGeneKit.Owned(comp, f) == null,
                    "Only families the animal has no gene of yet.")
            ],
            CrumbInfo.Label,
            // "Selected: ..." is built every frame, so it follows the level as it is changed in the details.
            rowLabel: family => GeneOf(family) is { } gene && AnimalGeneKit.Ladder(family).Count > 1
                ? $"{CrumbInfo.Label(family)}: {CrumbInfo.Label(gene)}"
                : CrumbInfo.Label(family),
            detailsSlot: (b, _, family) =>
            {
                b.Div(b2 =>
                {
                    if (family == null)
                    {
                        b2.Text("No family selected", Box().TextColor(ColoredText.SubtleGrayColor));
                    }
                    else
                    {
                        var ladder = AnimalGeneKit.Ladder(family);
                        b2.FormField("Level",
                            b3 =>
                            {
                                b3.InputNumber(LevelOf(family), l => chosen[family] = l, ladder[0].GeneLevel,
                                    ladder[^1].GeneLevel);
                            });
                    }
                }, style: Row(GenUI.GapTiny).ItemsCenter().H(StandardComponentSize.ButtonHeight_Default));
            },
            rowTooltip: f => FamilyTip(f),
            onApply: family =>
            {
                if (GeneOf(family) is { } gene) AnimalGeneUtility.AddGeneRespectingFamily(comp, gene);
            }));
        return;

        AnimalGeneDef? GeneOf(AnimalGeneFamilyTagDef family)
        {
            return AnimalGeneKit.AtLevel(family, LevelOf(family));
        }

        int LevelOf(AnimalGeneFamilyTagDef family)
        {
            if (!chosen.TryGetValue(family, out var level))
                chosen[family] = level = AnimalGeneKit.StartLevel(comp, family);
            return level;
        }
    }

    /// <summary>The ladder of a family, best first, so hovering a row says what the ranks are.</summary>
    private static string FamilyTip(AnimalGeneFamilyTagDef family)
    {
        var lines = AnimalGeneKit.Ladder(family).Reverse()
            .Select(g => $"  {g.GeneLevel}: {CrumbInfo.Label(g)} ({g.stability.ToStringWithSign()})");
        return $"{CrumbInfo.Label(family).Colorize(ColoredText.TipSectionTitleColor)}\n{string.Join("\n", lines)}";
    }
}