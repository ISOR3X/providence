using Providence.Components;
using VEF.AnimalGenes;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence.Compat.VEF.AnimalGenes;

/// <summary>
///     The genes of an animal (or egg, gamete or corpse) from Vanilla Expanded Framework's animal genes, as a table:
///     the gene, its family and a level that moves it up or down its family's ranks.
///     <para>
///         A family is a ladder of genes (horrible to perfect), and an animal has at most one of each, so the level
///         does not add a gene but swaps the one it has for the one of that rank. Adding and removing go through
///         <see cref="AnimalGeneUtility" />, which also applies what a gene does (its hediff, ability and stats).
///     </para>
/// </summary>
[RequiresMod("OskarPotocki.VanillaFactionsExpanded.Core")]
public class ThingSection_Genes() : SlottedSectionWorker<Thing>("Animal genes")
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;

    // Looked up once, and again only if the game reloads its content; ContentFinder searches every mod on each call.
    private static readonly CachedTexture StabilityIcon = new("UI/VRE_Stability");

    // For things that are not pawns (an egg, a gamete, a corpse): a pawn has a tab of its own, see PawnSection_AnimalGenes.
    protected override Slot AttachTo => TabWorker.Of<ThingTab_General>().Bottom;

    public override int Order => 200;

    /// <summary>The comp of the thing, or of the animal in a corpse: that is where the game's own gene tab looks.</summary>
    private static CompAnimalGenes? Comp(object obj)
    {
        return obj switch
        {
            Corpse c => c.InnerPawn?.TryGetComp<CompAnimalGenes>(),
            Thing t => t.TryGetComp<CompAnimalGenes>(),
            _ => null
        };
    }

    public override bool ShowFor(object obj)
    {
        return Comp(obj) != null;
    }

    protected override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var comp = Comp(t)!;
        // In the families' order unless a header is clicked, which keeps a row where it is when its level changes (the
        // comp's own list moves it to the end). A new list each frame, so the table sorts it again each frame; the
        // sorting itself it remembers.
        var genes = comp.genes.OrderBy(g => g.familyTag?.order ?? 0f).ThenBy(g => g.label).ToList();

        b.Heading(Label);
        if (genes.Count == 0)
            b.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
        else
            b.Table(genes, Columns(comp), RowHeight, g => g.defName,
                rowTooltip: g => g.DescriptionFull,
                style: TableMaxRows(RowsVisible, RowHeight));

        // Under the table even when it is empty, which is when a gene is most wanted.
        b.Div(b2 =>
        {
            b2.Button("Add gene", size: ComponentSize.Small, onClick: _ => AnimalGenePicker.Open(comp, ctx));
            // The totals the game's own gene tab has at its bottom, with its label and tooltip (VEF's own strings, so
            // they follow its translations). Stability is the sum of the genes'; it sets the lifespan factor.
            b2.Div(b3 =>
            {
                b3.Icon(StabilityIcon.Texture, size: ComponentSize.Small);
                b3.Text($"{"VRE_Stability".Translate().CapitalizeFirst()}: {AnimalGeneUtility.GetTotalStability(comp)}",
                    Box().TextColor(ColoredText.SubtleGrayColor));
            }, style: Row(GenUI.GapTiny).ItemsCenter().ML(Dimension.Auto()).PX(GenUI.GapTiny), draw: r =>
            {
                Widgets.DrawLightHighlight(r);
                Widgets.DrawHighlightIfMouseover(r);
            }).Tooltip(() => "VRE_StabilityDesc".Translate());
            b2.Div(b3 =>
            {
                b3.Text(
                    $"{"VRE_LifespanFactor".Translate().CapitalizeFirst()}: x{comp.LifeSpanFactor.ToStringPercent()}",
                    Box().TextColor(ColoredText.SubtleGrayColor));
            }, style: Row(GenUI.GapTiny).ItemsCenter().PX(GenUI.GapTiny), draw: r =>
            {
                Widgets.DrawLightHighlight(r);
                Widgets.DrawHighlightIfMouseover(r);
            }).Tooltip(() => "VRE_LifespanFactorDesc".Translate());
        }, style: Row(GenUI.GapTiny).ItemsCenter());
    }

    private static IReadOnlyList<TableColumn<AnimalGeneDef>> Columns(CompAnimalGenes comp)
    {
        return
        [
            TableColumns.DrawnIcon<AnimalGeneDef>(AnimalGeneKit.DrawIcon),
            TableColumn<AnimalGeneDef>.Text("Family", g => g.familyTag?.LabelCap.ToString() ?? "-",
                TableColumnWidth.Fill(2f), align: TableCellAlign.Start, sortable: true),
            TableColumns.DefLabel<AnimalGeneDef>("Gene", TableColumnWidth.Fill(3f)),
            new TableColumn<AnimalGeneDef>("Level", (cell, g) => DrawLevel(cell, comp, g))
            {
                Width = TableColumnWidth.Fixed(90f),
                Align = TableCellAlign.Center,
                // By the rank, not by the text of the gene ("good vitality" and the like).
                Sort = (a, b) => a.GeneLevel.CompareTo(b.GeneLevel)
            },
            new TableColumn<AnimalGeneDef>("Stability", (cell, g) =>
                cell.Text(g.stability.ToStringWithSign(), Box().TextColor(ColoredText.SubtleGrayColor)))
            {
                Width = TableColumnWidth.Fixed(80f),
                Align = TableCellAlign.Center,
                // As a number: "+1" and "-2" would sort as text.
                Sort = (a, b) => a.stability.CompareTo(b.stability)
            },
            TableColumns.InfoButton<AnimalGeneDef>(g => new Dialog_InfoCard(g)),
            TableColumns.DeleteButton<AnimalGeneDef>(g => Remove(comp, g), "Takes the gene away.")
        ];
    }

    /// <summary>
    ///     The rank within the family, from the worst gene up. A gene that is the only one of its family (the
    ///     fertility one) has no ranks to move between.
    /// </summary>
    private static void DrawLevel(UIBranch cell, CompAnimalGenes comp, AnimalGeneDef gene)
    {
        var ladder = gene.familyTag == null ? [] : AnimalGeneKit.Ladder(gene.familyTag);
        if (ladder.Count < 2)
        {
            cell.Text("-", Box().TextColor(ColoredText.SubtleGrayColor));
            return;
        }

        cell.InputNumber(gene.GeneLevel, level =>
            {
                // A level the family has no gene for is typed through on the way to one that it has: do nothing.
                if (AnimalGeneKit.AtLevel(gene.familyTag!, level) is { } other && other != gene)
                    AnimalGeneUtility.AddGeneRespectingFamily(comp, other);
            }, ladder[0].GeneLevel, ladder[^1].GeneLevel, size: ComponentSize.Small, style: Box().WFull())
            .Tooltip(() => "Rank in the family: the higher, the better the gene.");
    }

    private static void Remove(CompAnimalGenes comp, AnimalGeneDef gene)
    {
        // RemoveGene takes the ability off the pawn without asking whether it has any; one that never got the gene the
        // usual way may not. Then there is nothing to take off, only the entry.
        if (gene.abilityToAdd != null && comp.parent is Pawn { abilities: null })
        {
            comp.genes.Remove(gene);
            comp.ResetCaches();
        }
        else
        {
            AnimalGeneUtility.RemoveGene(comp, gene);
        }

        // With no genes left the animal looks never to have been given any, and gets its breed's again on load.
        if (comp.genes.Count == 0) comp.SetInheritedGenes(comp.genes);
    }
}