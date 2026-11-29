using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;
using Random = System.Random;

/// <summary>
///     Adds single genes to a pawn, whatever its xenotype: the xenotype keeps its name and its own genes, and the gene
///     goes in next to them as an endogene (inherited) or a xenogene (implanted). Shows the pawn's genes as a table,
///     with under it the button that opens the picker and the totals of the genes' biostats.
/// </summary>
public class PawnSection_Genes() : SectionWorker<Pawn>("Genes", SectionCategory.General)
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;
    private const float IconSize = 24f;

    // The frames the game draws behind a gene's icon, by where the gene comes from. Looked up once, and again only if
    // the game reloads its content.
    private static readonly CachedTexture EndogeneBackground = new("UI/Icons/Genes/GeneBackground_Endogene");
    private static readonly CachedTexture XenogeneBackground = new("UI/Icons/Genes/GeneBackground_Xenogene");
    private static readonly CachedTexture ArchiteBackground = new("UI/Icons/Genes/GeneBackground_ArchiteGene");

    public override int Order => 51;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.BiotechActive && obj is Pawn { genes: not null } p && p.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        // Endogenes first, then xenogenes; a new list each frame, which the table sorts again (it remembers how).
        var genes = new List<Gene>([.. t.genes.Endogenes, .. t.genes.Xenogenes]);

        if (genes.Count == 0)
            b.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
        else
            b.Table(genes, Columns(t), RowHeight, g => (t.genes.IsXenogene(g) ? "x" : "e") + g.def.defName,
                rowTooltip: g => RowTip(g),
                style: TableMaxRows(RowsVisible, RowHeight));

        // Under the table even when it is empty, which is when a gene is most wanted.
        b.Div(b2 =>
        {
            b2.Button("Add gene...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenPicker(t, ctx));
            b2.Button("Presets", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenPresets(t));

            // What the game's own gene tab totals at its bottom: an overridden gene does not count.
            var counted = genes.Where(g => !g.Overridden).ToList();
            var complexity = counted.Sum(g => g.def.biostatCpx);
            var metabolism = counted.Sum(g => g.def.biostatMet);
            var archites = counted.Sum(g => g.def.biostatArc);
            b2.Div(b3 =>
            {
                Badge(b3, GeneUtility.GCXTex.Texture, complexity.ToString(), null, "ComplexityTotal",
                    "ComplexityTotalDesc");
                // Below the game's minimum is what the picker's "within limits" keeps out.
                Badge(b3, GeneUtility.METTex.Texture, metabolism.ToStringWithSign(),
                    metabolism < GeneTuning.BiostatRange.TrueMin ? ComponentColor.Warning.ToColor() : null,
                    "MetabolismTotal", "MetabolismTotalDesc");
                Badge(b3, GeneUtility.ARCTex.Texture, archites.ToString(), null, "ArchitesRequired",
                    "ArchitesRequiredDesc");
            }, style: Row(GenUI.GapTiny).ItemsCenter().MarginLeft(Dimension.Auto()));
        }, style: Row(GenUI.GapTiny).ItemsCenter());
    }

    /// <summary>A way to set a pawn's genes in one go; add one here to have it in the menu.</summary>
    private sealed record GenePreset(string Label, string Description, Action<Pawn> Apply);

    private static readonly GenePreset[] Presets =
    [
        new("None", "Takes every gene away and makes the pawn a baseliner. The natural skin and hair colour genes " +
                    "stay: without them the pawn has no colours to go by.", ClearGenes)
    ];

    private static void OpenPresets(Pawn pawn)
    {
        Find.WindowStack.Add(new FloatMenu(Presets
            .Select(preset => new FloatMenuOption(preset.Label, () => preset.Apply(pawn), MenuOptionPriority.Default,
                r => TooltipHandler.TipRegion(r, preset.Description)))
            .ToList()));
    }

    private static void ClearGenes(Pawn pawn)
    {
        foreach (var gene in pawn.genes.GenesListForReading.ToList())
            if (gene.def.endogeneCategory is not (EndogeneCategory.Melanin or EndogeneCategory.HairColor))
                pawn.genes.RemoveGene(gene);

        // No genes left to be a xenotype by: what it was named after is gone.
        pawn.genes.SetXenotypeDirect(XenotypeDefOf.Baseliner);
        pawn.genes.iconDef = null;
        pawn.genes.hybrid = false;
    }

    private static void Badge(UIBranch b, Texture icon, string value, Color? color, string titleKey, string descKey)
    {
        b.Div(b2 =>
        {
            b2.Icon(icon, size: ComponentSize.Small);
            b2.Text(value, style: Box().TextColor(color ?? ColoredText.SubtleGrayColor));
        }, style: Row(GenUI.GapTiny).ItemsCenter().PadX(GenUI.GapTiny), draw: r =>
        {
            Widgets.DrawLightHighlight(r);
            Widgets.DrawHighlightIfMouseover(r);
        }).Tooltip(() =>
            titleKey.Translate().CapitalizeFirst().Colorize(ColoredText.TipSectionTitleColor) + "\n\n" +
            descKey.Translate());
    }

    private static IReadOnlyList<TableColumn<Gene>> Columns(Pawn pawn)
    {
        return
        [
            new TableColumn<Gene>("", (cell, g) => cell.Div(
                draw: r => DrawGeneIcon(r, g, pawn.genes.IsXenogene(g)),
                style: Box().Size(IconSize, IconSize).Shrink(0f))) { Width = TableColumnWidth.Fixed(40f) },
            TableColumn<Gene>.Text("Gene",
                g => g.def.LabelCap.Colorize(g.Active ? Color.white : ColoredText.SubtleGrayColor),
                TableColumnWidth.Fill(3f), comparison: StringComparison.CurrentCultureIgnoreCase, sortable: true,
                sortText: g => g.def.LabelCap),
            TableColumn<Gene>.Text("Category", g => g.def.displayCategory?.LabelCap ?? "",
                TableColumnWidth.Fixed(130f), ColoredText.SubtleGrayColor, sortable: true),
            TableColumn<Gene>.Text("Type", g => pawn.genes.IsXenogene(g) ? "Xenogene" : "Endogene",
                TableColumnWidth.Fixed(90f), ColoredText.SubtleGrayColor, sortable: true),
            BiostatColumn<Gene>("Complexity", "ComplexityDesc", GeneUtility.GCXTex.Texture, g => g.def.biostatCpx,
                "0"),
            BiostatColumn<Gene>("Metabolism", "MetabolismDesc", GeneUtility.METTex.Texture, g => g.def.biostatMet,
                "+0;-0;0"),
            BiostatColumn<Gene>("Archite capsules", "ArchitesRequiredDesc", GeneUtility.ARCTex.Texture,
                g => g.def.biostatArc, "0;-0;"),
            TableColumns.DeleteButton<Gene>(g => pawn.genes.RemoveGene(g), "Takes the gene away.")
        ];
    }

    /// <summary>
    ///     The icon the way the game's gene tab draws it: on the frame of its kind (archite, xenogene or endogene), and
    ///     greyed while the gene is not active.
    /// </summary>
    private static void DrawGeneIcon(Rect r, Gene gene, bool xenogene)
    {
        var background = gene.def.biostatArc > 0 ? ArchiteBackground :
            xenogene ? XenogeneBackground : EndogeneBackground;
        var iconColor = gene.def.IconColor;
        using (new GUIColor(gene.Active ? Color.white : ColoredText.SubtleGrayColor))
        {
            GUI.DrawTexture(r, background.Texture);
            if (!gene.Active) iconColor.a = 0.75f;
            Widgets.DefIcon(r, gene.def, scale: 0.9f, color: iconColor);
        }
    }

    private static string RowTip(Gene gene)
    {
        var tip = gene.def.DescriptionFull;
        if (gene.Active) return tip;
        var why = gene.Overridden ? "Overridden by a conflicting gene." : "Inactive.";
        return gene.LabelCap.Colorize(ColoredText.TipSectionTitleColor) + "\n\n" + tip + "\n\n" +
               why.Colorize(ComponentColor.Error.ToColor());
    }

    private static void OpenPicker(Pawn pawn, IEditorContext ctx)
    {
        var fit = new GeneFit(pawn);
        // Chosen in the details and kept while the picker is open, so a run of genes is added the same way. A pawn
        // whose xenotype is inheritable gets endogenes by default, as the genes of such a xenotype are.
        var type = pawn.genes.Xenotype.inheritable && !pawn.genes.UniqueXenotype
            ? GeneType.Endogene
            : GeneType.Xenogene;

        Find.WindowStack.Add(new Window_Table<GeneDef>(
            GeneUtility.GenesInOrder,
            [
                // TableColumn<GeneDef>.Text("Status", def => fit.Status(def), TableColumnWidth.Fixed(90f),
                // ColoredText.SubtleGrayColor, sortable: true),
                // TableColumns.Icon<GeneDef>(def => fit.Status(def).Length > 0 ? TexButton.Banish : null,
                // def => ComponentColor.Error.Text(), size: ComponentSize.Large),
                TableColumns.Icon<GeneDef>(def => def.Icon, def => def.IconColor, size: ComponentSize.Large),
                // TableColumns.DefLabel<GeneDef>("Gene", TableColumnWidth.Fill(3f)),
                // Coloured when it does not fit; the reasons are in the row's tooltip and the details.
                TableColumn<GeneDef>.Text("Gene",
                    def => CrumbInfo.Label(def).Colorize(FitReasons.LabelColor(fit, def)),
                    TableColumnWidth.Fill(2f), comparison: StringComparison.CurrentCultureIgnoreCase, sortable: true,
                    sortText: CrumbInfo.Label),
                TableColumn<GeneDef>.Text("Category", def => def.displayCategory?.LabelCap ?? "",
                    TableColumnWidth.Fixed(130f), ColoredText.SubtleGrayColor, sortable: true),
                BiostatColumn<GeneDef>("Complexity", "ComplexityDesc", GeneUtility.GCXTex.Texture,
                    def => def.biostatCpx, "0"),
                BiostatColumn<GeneDef>("Metabolism", "MetabolismDesc", GeneUtility.METTex.Texture,
                    def => def.biostatMet,
                    "+0;-0;0"),
                BiostatColumn<GeneDef>("Archite capsules", "ArchitesRequiredDesc", GeneUtility.ARCTex.Texture,
                    def => def.biostatArc,
                    "0;-0;"),
                TableColumns.Source<GeneDef>(def => def),
            ],
            ctx.Window,
            "Add gene",
            [
                new RowFilter_DefContentSource<GeneDef>(),
                new RowFilter_Property<GeneDef>("Category", def => def.displayCategory?.LabelCap.ToString()),
                new RowFilter_Property<GeneDef>("Endogene category",
                    def => def.endogeneCategory != EndogeneCategory.None
                        ? def.endogeneCategory.ToString().ReadableCamelCase()
                        : null),
                new RowFilter_Property<GeneDef>("Gives",
                    def => Gives(def)),
                new RowFilter_Toggle<GeneDef>("Compatible", fit.Compatible,
                    "Only genes that can be added and will work: not already had, prerequisite present, no conflict " +
                    "with an active gene, old enough, not disabled by the pawn's mutant type.", true),
                new RowFilter_Toggle<GeneDef>("Within limits", fit.WithinLimits,
                    "The game's restrictions for building a xenotype: no archite genes, and metabolism may not drop " +
                    "below the minimum. Leave off to ignore them, as the xenotype editor's \"ignore restrictions\"."),
                new RowFilter_Toggle<GeneDef>("Hide owned", def => fit.Has(def) == null,
                    "Hide genes the pawn already has."),
            ],
            def => def.LabelCap,
            detailsSlot: (b, _, selected) => DrawDetails(b, pawn, fit, selected, type, t => type = t),
            rowTooltip: def => FitReasons.Tooltip(fit, def, def.DescriptionFull),
            onApply: def =>
            {
                if (pawn.genes.AddGene(def, type == GeneType.Xenogene) == null)
                    Messages.Message($"{pawn.LabelShortCap} already has {def.LabelCap} as an endogene.",
                        MessageTypeDefOf.RejectInput, false);
            },
            isOwned: def => fit.Has(def) != null));
    }

    /// <summary>
    ///     A narrow numeric column for one of a gene's biostats, headed by the game's own icon for it (the header
    ///     text it would otherwise need makes the column wider than its numbers). The name and the game's description
    ///     of the stat are on hover; clicking still sorts, with the arrow beside the icon.
    /// </summary>
    private static TableColumn<TRow> BiostatColumn<TRow>(string name, string descKey, Texture2D icon,
        Func<TRow, int> value, string format)
    {
        var tip = name.Colorize(ColoredText.TipSectionTitleColor) +
                  (descKey.CanTranslate() ? "\n\n" + descKey.Translate() : "");
        return new TableColumn<TRow>(name, (cell, row) =>
            cell.Text(value(row).ToString(format), Box().NoWrap().TextColor(ColoredText.SubtleGrayColor)))
        {
            Width = TableColumnWidth.Fixed(60f),
            Align = TableCellAlign.Center,
            SortKey = row => value(row),
            DrawHeader = (cell, header) => cell.Button(
                header.Sorted == TableSortDirection.None ? null :
                header.Sorted == TableSortDirection.Descending ? "▼" : "▲",
                icon, onClick: _ => header.ToggleSorting(true),
                variant: ComponentVariant.Ghost, style: header.ButtonStyle).Tooltip(() => tip)
        };
    }

    /// <summary>What a gene does to a pawn, as short tags for a filter: the parts of the pawn it touches.</summary>
    private static IEnumerable<string> Gives(GeneDef def)
    {
        if (!def.abilities.NullOrEmpty()) yield return "Abilities";
        if (!def.forcedTraits.NullOrEmpty()) yield return "Forced traits";
        if (!def.suppressedTraits.NullOrEmpty()) yield return "Suppressed traits";
        if (!def.statOffsets.NullOrEmpty() || !def.statFactors.NullOrEmpty()) yield return "Stats";
        if (!def.capMods.NullOrEmpty()) yield return "Capacities";
        if (!def.aptitudes.NullOrEmpty()) yield return "Aptitudes";
        if (def.passionMod != null) yield return "Passion";
        if (def.disabledWorkTags != WorkTags.None) yield return "Disabled work";
        if (!def.disablesNeeds.NullOrEmpty()) yield return "Disabled needs";
        if (!def.makeImmuneTo.NullOrEmpty()) yield return "Immunities";
        if (def.skinColorBase.HasValue || def.skinColorOverride.HasValue || def.hairColorOverride.HasValue ||
            def.forcedHair != null || def.bodyType.HasValue)
            yield return "Appearance";
    }

    private static void DrawDetails(UIBranch b, Pawn pawn, GeneFit fit, GeneDef? selected, GeneType type,
        Action<GeneType> setType)
    {
        var genes = new List<Gene>([.. pawn.genes.Endogenes, .. pawn.genes.Xenogenes]);

        // Option 1: Diff cards
        b.Div(b4 =>
        {
            b4.Collapsible("Diff", b6 =>
            {
                
            b6.Div(b2 =>
            {
                foreach (var (i, g) in genes.Index())
                {
                    b2.Div(draw: r =>
                    {
                        if (i == 3)
                        {
                            Widgets.DrawHighlight(r);
                            Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
                        }
                        else if (i % 5 == 0)
                            ProfilerGui.Fill(r, Colors.Error with { a = 0.3f });
                        else if (i % 3 == 0)
                            ProfilerGui.Fill(r, Colors.Success with { a = 0.3f });
                        else
                            Widgets.DrawHighlight(r);

                        Widgets.DrawHighlightIfMouseover(r);
                        TooltipHandler.TipRegion(r, RowTip(g));
                        DrawGeneIcon(r.ContractedBy(4f), g, pawn.genes.IsXenogene(g));
                    }).Size(40f, 40f).Shrink(0f);
                }
            }, draw: r => {Widgets.DrawLightHighlight(r);}).Row(4f).MarginBottom(4f).FlexWrap().MinHeight(92f).Padding(4f);
            });
        }).Column().WidthFull();
        // Option 2: Diff table
        /*b.Text("Diff").MarginBottom(-12f);
        var s = TableMaxRows(7, RowHeight).Merge(new Style());
        b.Table(genes, Columns(pawn), RowHeight, g => (pawn.genes.IsXenogene(g) ? "x" : "e") + g.def.defName,
            rowTooltip: g => RowTip(g), drawRow: (r, g) =>
            {
                var i = genes.IndexOf(g);
                if (i == 3)
                {
                    // Widgets.DrawHighlight(r);
                    Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
                }
                else if (i % 5 == 0)
                    ProfilerGui.Fill(r, Colors.Error with { a = 0.1f });
                else if (i % 3 == 0)
                    ProfilerGui.Fill(r, Colors.Success with { a = 0.1f });
                // else
                    // Widgets.DrawHighlight(r);
            },
            style: s.Padding(12f));*/

        if (selected == null)
        {
            b.Text("No gene selected",
                Box().TextColor(ColoredText.SubtleGrayColor).Anchor(TextAnchor.MiddleCenter).WidthFull().HeightFull());
            return;
        }

        b.Div(b2 =>
        {
            b2.FormField("Gene type", b3 => b3.Button(type == GeneType.Endogene ? "Endogene" : "Xenogene", onClick: _ =>
                    Find.WindowStack.Add(new FloatMenu([
                        new FloatMenuOption("Endogene (inherited)", () => setType(GeneType.Endogene)),
                        new FloatMenuOption("Xenogene (implanted)", () => setType(GeneType.Xenogene))
                    ])), style: Box().Width(140f)))
                .OnHover(Widgets.DrawHighlight).Tooltip(() =>
                    "Endogenes are inherited by children; xenogenes are implanted and are not.");
            b2.Div(b3 =>
            {
                
            FitReasons.Draw(b3, fit, selected);
            }).Column();
        }).Row().JustifyBetween();

        
    }
}