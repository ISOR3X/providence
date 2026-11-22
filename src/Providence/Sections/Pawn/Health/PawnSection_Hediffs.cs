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
using static Void.Styles;

/// <summary>
///     A pawn's hediffs as a table: severity and delete are in the row, clicking a row selects it and shows the rest of
///     what can be edited under the table. Under that, an Add button and a few actions that apply to all of them.
///     <para>
///         The selected hediff is only remembered (weakly) in this section: a hediff belongs to one pawn, so one that is
///         not in the shown pawn's list simply counts as nothing selected.
///     </para>
/// </summary>
public class PawnSection_Hediffs() : SectionWorker<Pawn>("Hediffs", SectionCategory.Health)
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;

    // Keyed on the color: styles are never freed, so one per color seen, not one per row and frame.
    private static readonly StyleCache<Color> LabelStyles = new(c => Box().NoWrap().MinWidth(0f).TextColor(c));

    // The unit after a severity in the table.
    private static readonly Style UnitStyle = Box().NoWrap().TextColor(ColoredText.SubtleGrayColor);

    private System.WeakReference<Hediff>? _selected;

    private bool _showHidden;

    public override int Order => 10;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { health.hediffSet: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        // A new list each frame, so the table is not sortable: it would forget its order at every one of them.
        var hediffs = VisibleHediffs(t);
        var selected = Selected(hediffs);

        b.Div(b2 =>
        {
            if (hediffs.Count == 0) b2.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
            else
                b2.Table(hediffs, GetColumns(t, ctx), RowHeight, RowsVisible, h => h.loadID.ToString(),
                    highlightRow: h => h == selected,
                    onRowClick: h => _selected = h == selected ? null : new System.WeakReference<Hediff>(h),
                    onRowHover: (r, h) => TooltipHandler.TipRegion(r, h.GetTooltip(t, false)));

            b2.Div(b3 =>
            {
                b3.Button("Add hediff", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => OpenTable(t, ctx), id: "add");
                b3.Button("Heal injuries", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => HealthUtility.HealNonPermanentInjuriesAndRestoreLegs(t), id: "heal",
                    onHover: r => TooltipHandler.TipRegion(r, "Heals every injury that is not permanent."));
                b3.Button("Tend all", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => TendAll(t), id: "tend");
                b3.Button("Remove all", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        $"Remove every hediff from {t.LabelShortCap}? Missing parts and implants go too.",
                        t.health.RemoveAllHediffs, true)), id: "clear");
                b3.Button("Table options", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    style: Box().MarginLeft(Dimension.Auto()), onClick: _ => OpenTableOptions(), id: "options");
            }, style: Row(GenUI.GapTiny));
        }, style: Column(GenUI.GapSmall));
    }

    /// <summary>
    ///     The hediffs the health tab lists, which is vanilla's own rule (<see cref="HealthCardUtility" />, reachable
    ///     as Assembly-CSharp is publicized): of the missing parts only the topmost, and the rest only once visible.
    ///     With <see cref="_showHidden" /> everything.
    /// </summary>
    private List<Hediff> VisibleHediffs(Pawn pawn)
    {
        return _showHidden ? pawn.health.hediffSet.hediffs.ToList() : [.. HealthCardUtility.VisibleHediffs(pawn, true)];
    }

    private Hediff? Selected(List<Hediff> hediffs)
    {
        return _selected != null && _selected.TryGetTarget(out var h) && hediffs.Contains(h) ? h : null;
    }

    private IReadOnlyList<TableColumn<Hediff>> GetColumns(Pawn pawn, IEditorContext ctx)
    {
        return
        [
            // The colors of the health tab: the hediff's own label color, and the part's by how hurt it is (red for
            // the whole body, as there).
            new TableColumn<Hediff>("Hediff", (cell, h) => cell.Text(h.LabelCap, LabelStyles.Get(h.LabelColor)))
                { Width = TableColumnWidth.Fill(4f), Align = TableCellAlign.Start },
            new TableColumn<Hediff>("Part", (cell, h) => cell.Text(h.Part != null
                ? h.Part.LabelCap
                : "WholeBody".Translate(), LabelStyles.Get(h.Part != null
                ? HealthUtility.GetPartConditionLabel(pawn, h.Part).Second
                : HealthUtility.RedColor))) { Width = TableColumnWidth.Fill(4f), Align = TableCellAlign.Start },
            TableColumn<Hediff>.Text("Stage", StageText, TableColumnWidth.Fill(1f), ColoredText.SubtleGrayColor),
            new TableColumn<Hediff>("Severity", (cell, h) =>
            {
                // A level is not shown here: under a severity header its number reads as a severity. It is edited in
                // the options below.
                if (!HediffSection_Severity.HasSeverity(h) || h is Hediff_Level)
                {
                    cell.Text("-", UnitStyle);  
                    return;
                }

                var edit = HediffSection_Severity.EditOf(h);
                // cell.InputNumber(edit.Value, edit.Set, edit.Min, edit.Max,
                //     size: ComponentSize.Small, style: Box().Width(80f), id: "severity");
                cell.Text(edit.Value + edit.Suffix.Trim(), UnitStyle);
            }) { Width = TableColumnWidth.Fill(1f), Align = TableCellAlign.Start },
            // TableColumn<Hediff>.Text("Tended", h => h.TryGetComp<HediffComp_TendDuration>() is { IsTended: true }
            //     ? "Yes"
            //     : "", TableColumnWidth.Fixed(80f), ColoredText.SubtleGrayColor, align: TableCellAlign.Center),
            new TableColumn<Hediff>("", (cell, h) => cell.Button("View", variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, onClick: _ => ctx.Navigate(h), id: "view"))
                { Width = TableColumnWidth.Fixed(64f) },
            // The "i" of the health tab: opens vanilla's info card for the hediff.
            new TableColumn<Hediff>("", (cell, h) => cell.Button(icon: TexButton.Info, variant: ComponentVariant.Ghost,
                    size: ComponentSize.Small, onClick: _ => Find.WindowStack.Add(new Dialog_InfoCard(h)),
                    onHover: r => TooltipHandler.TipRegion(r, "DefInfoTip".Translate()), id: "info"))
                { Width = TableColumnWidth.Fixed(24f) },
            new TableColumn<Hediff>("", (cell, h) => cell.Button("×", variant: ComponentVariant.Ghost,
                    size: ComponentSize.Small, onClick: _ => pawn.health.RemoveHediff(h), id: "remove"))
                { Width = TableColumnWidth.Fixed(36f) }
        ];
    }

    /// <summary>
    ///     The stage the hediff is in: its label, or "Stage N" for an unlabeled one when there are several to tell apart.
    ///     A hediff with one unlabeled stage (or none) has nothing to show.
    /// </summary>
    private static string StageText(Hediff h)
    {
        if (h.CurStage is not { } stage) return "-";
        var index = h.CurStageIndex;
        return !stage.label.NullOrEmpty() || h.def.stages.Count > 1 ? HediffSection_Stage.StageLabel(h.def, index) : "";
    }

    private void OpenTableOptions()
    {
        Find.WindowStack.Add(new FloatMenu([
            new FloatMenuOptionToggle("Show hidden hediffs", () => _showHidden, on => _showHidden = on)
        ]));
    }

    private static void TendAll(Pawn pawn)
    {
        foreach (var h in pawn.health.hediffSet.hediffs.ToList())
            if (h.TendableNow(true))
                h.Tended(1f, 1f);
    }

    private void OpenTable(Pawn pawn, IEditorContext ctx)
    {
        // The part the user chose, kept from one hediff to the next; null while they have not (each def then starts
        // where the game would put it). `assigned` is what the current draft was given, to tell a choice from that.
        BodyPartRecord? part = null;
        BodyPartRecord? assigned = null;
        Hediff? draft = null;

        // The hediff that would be added for the selected def. It is made once per selection, so what is edited in the
        // details is what gets added. A chosen part that does not fit the def is not used.
        Hediff Draft(HediffDef def)
        {
            if (draft?.def == def) return draft;
            assigned = part != null && HediffParts.IsValid(pawn, def, part) ? part : HediffParts.Initial(pawn, def);
            return draft = HediffMaker.MakeHediff(def, pawn, assigned);
        }

        Find.WindowStack.Add(new Window_Table<HediffDef>(
            [.. DefDatabase<HediffDef>.AllDefs.OrderBy(def => def.label)],
            [
                TableColumn<HediffDef>.Text("Hediff", def => CrumbInfo.Label(def), TableColumnWidth.Fill(3f),
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<HediffDef>.Text("Kind", def => Kind(def), TableColumnWidth.Fixed(100f),
                    ColoredText.SubtleGrayColor),
                TableColumn<HediffDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Add hediff",
            [
                new RowFilter_DefContentSource<HediffDef>(),
                new RowFilter_Property<HediffDef>("Kind", Kind),
                new RowFilter_Property<HediffDef>("Class", def => def.hediffClass?.Name.ReadableCamelCase())
            ],
            CrumbInfo.Label,
            detailsSlot: (b, _, selected) => b.Div(row =>
            {
                if (selected == null)
                    b.Text("No item selected", Box().TextColor(ColoredText.SubtleGrayColor).Anchor(TextAnchor.MiddleCenter).WidthFull().HeightFull());
                else
                {
                    var h = Draft(selected);
                    HediffPanel.Draw(row, h, ctx);
                    if (h.Part != assigned) part = h.Part;
                }
            }, style: Column(GenUI.GapTiny).MinHeight(
                (StandardComponentSize.ButtonHeight_Default + GenUI.GapTiny) - GenUI.GapTiny)),
            onRowHover: (r, def) => TooltipHandler.TipRegion(r, def.description),
            onApply: def =>
            {
                var added = Draft(def);
                // The hediff that was edited is the one that is tried out and added.
                DeathGuard.Confirm(pawn, () => DeathGuard.CauseIfAdded(pawn, added),
                    () => ConfirmMerge(pawn, added), $"Adding {CrumbInfo.Label(def)}");
            }));
    }

    /// <summary>
    ///     Adds the hediff, asking first when the game would merge it into one the pawn has (severities add up and the
    ///     age resets, and what was set here besides is lost). The hediff that survives is selected.
    /// </summary>
    private void ConfirmMerge(Pawn pawn, Hediff added)
    {
        var into = WouldMergeInto(pawn, added);

        void Add()
        {
            pawn.health.AddHediff(added, added.Part);
            _selected = new System.WeakReference<Hediff>(into ?? added);
        }

        if (into == null)
        {
            Add();
            return;
        }

        var where = added.Part?.LabelCap ?? "the whole body";
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            $"{pawn.LabelShortCap} already has {added.LabelCap} on {where}. Adding it merges it into that one: " +
            "the severities are added together and its age resets. Settings made here, like tending, are lost. Add anyway?",
            Add, true, "Merges with existing"));
    }

    /// <summary>
    ///     The hediff on the pawn that <paramref name="added" /> would be merged into when added, or null if it would
    ///     be a hediff of its own. The game merges the same def on the same part (severities add up, the age
    ///     resets), except where a class says otherwise. A part left for the game to choose is not known here.
    /// </summary>
    private static Hediff? WouldMergeInto(Pawn pawn, Hediff added)
    {
        var existing = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == added.def && h.Part == added.Part);
        return existing switch
        {
            null or Hediff_DarknessExposure => null,
            // As Hediff_Injury.TryMergeWith: neither tended nor permanent.
            Hediff_Injury injury => injury.def.injuryProps.canMerge && !injury.IsTended() && !injury.IsPermanent() &&
                                    !added.IsTended() && !added.IsPermanent()
                ? existing
                : null,
            Hediff_ChemicalDependency dependency => added is Hediff_ChemicalDependency other &&
                                                    other.chemical == dependency.chemical
                ? existing
                : null,
            _ => existing
        };
    }

    private static string Kind(HediffDef def)
    {
        if (def.hediffClass != null && typeof(Hediff_Injury).IsAssignableFrom(def.hediffClass)) return "Injury";
        if (def.hediffClass == typeof(Hediff_MissingPart)) return "Missing part";
        if (def.chronic) return "Chronic";
        if (def.makesSickThought) return "Illness";
        return def.isBad ? "Harmful" : "Beneficial";
    }
}