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
                b2.Table(hediffs, GetColumns(t), RowHeight, RowsVisible, h => h.loadID.ToString(),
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
            

            b2.Collapsible("Selected: ".Colorize(ColoredText.SubtleGrayColor) + (selected != null ? selected.LabelCap : "None"), b3 =>
            {
                if (selected == null) return;
                DrawDetails(b3, t, selected);
            }, disabled: selected == null);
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

    private IReadOnlyList<TableColumn<Hediff>> GetColumns(Pawn pawn)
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
                if (!HasSeverity(h) || h is Hediff_Level)
                {
                    cell.Text("-", UnitStyle);  
                    return;
                }

                var edit = EditOf(h);
                // cell.InputNumber(edit.Value, edit.Set, edit.Min, edit.Max,
                //     size: ComponentSize.Small, style: Box().Width(80f), id: "severity");
                cell.Text(edit.Value + edit.Suffix.Trim(), UnitStyle);
            }) { Width = TableColumnWidth.Fill(1f), Align = TableCellAlign.Start },
            // TableColumn<Hediff>.Text("Tended", h => h.TryGetComp<HediffComp_TendDuration>() is { IsTended: true }
            //     ? "Yes"
            //     : "", TableColumnWidth.Fixed(80f), ColoredText.SubtleGrayColor, align: TableCellAlign.Center),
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
    ///     How a hediff's severity is edited, as the whole number shown, its range, and how to set it.
    ///     <see cref="Suffix" /> is the unit shown after the number: "%" for everything but a level, which is a plain
    ///     number (and has the word "Level" as its label instead).
    /// </summary>
    private readonly record struct SeverityEdit(int Value, int Min, int Max, Action<int> Set, string Suffix);

    /// <summary>
    ///     Whether the severity means anything for the hediff. An implant, an added part or a missing part just is or
    ///     is not there: the number would only be one that does nothing.
    /// </summary>
    private static bool HasSeverity(Hediff h)
    {
        return h is not (Hediff_Implant or Hediff_MissingPart);
    }

    /// <summary>
    ///     Levels (a psylink) are their own number that overwrites the severity every tick, so they are edited through
    ///     it. Everything else is shown as a percentage: a fraction of the whole, and for an injury (whose severity is
    ///     the damage taken, in hit points) the share of what its part can take, so that higher is worse as with the rest.
    /// </summary>
    private static SeverityEdit EditOf(Hediff h)
    {
        if (h is Hediff_Level level)
        {
            var levelMin = Mathf.Max(1, Mathf.CeilToInt(level.def.minSeverity));
            // A level has no limit in some defs; the input has its own then.
            var levelMax = level.def.maxSeverity > 9999f ? 9999 : Mathf.FloorToInt(level.def.maxSeverity);
            return new SeverityEdit(level.level, levelMin, Mathf.Max(levelMin, levelMax), v => SetLevel(level, v),
                "");
        }

        var max = h.def.maxSeverity;
        if (h is Hediff_Injury && h.Part != null) max = Mathf.Min(max, h.Part.def.GetMaxHealth(h.pawn));
        // No limit in the def: the point of death if there is one, or a whole.
        if (max > 100000f) max = h.def.lethalSeverity > 0f ? h.def.lethalSeverity : 1f;
        // An injury's 100% is what its part can take; for the rest it is a whole (1.0), as vanilla's own severities go.
        var scale = h is Hediff_Injury ? 100f / Mathf.Max(max, 1f) : 100f;
        return new SeverityEdit(Mathf.RoundToInt(h.Severity * scale), 1, Mathf.Max(1, Mathf.RoundToInt(max * scale)),
            v => SetSeverity(h, v / scale, $"Setting {h.LabelCap} to {v}%"), "%");
    }

    /// <summary>Sets a severity, asking first if it would kill the pawn.</summary>
    private static void SetSeverity(Hediff h, float severity, string what)
    {
        DeathGuard.Confirm(h.pawn, () => DeathGuard.CauseIfSeverity(h, severity), () => h.Severity = severity, what);
    }

    private static void SetPart(Hediff h, BodyPartRecord? part)
    {
        DeathGuard.Confirm(h.pawn, () => DeathGuard.CauseIfPart(h, part), () => h.Part = part,
            $"Moving {h.LabelCap} to {part?.LabelCap ?? "the whole body"}");
    }

    /// <summary>
    ///     Vanilla's own way to change a level. A psylink is told not to send its "level gained" letter, but still
    ///     grants the psycast of each new level, as it does in the game.
    /// </summary>
    private static void SetLevel(Hediff_Level level, int target)
    {
        if (level is Hediff_Psylink psylink) psylink.ChangeLevel(target - psylink.level, false);
        else level.SetLevelTo(target);
        // The severity follows the level on the next tick, which a paused game does not have: the stage is read from it.
        level.Severity = level.level;
    }

    /// <summary>
    ///     Moves a hediff to the start of a stage. A stage is only the severity (or level) it falls in, so this is the
    ///     lowest one that is in it. What the stage does (a pregnancy's trimester message, say) happens as it would in
    ///     the game.
    /// </summary>
    private static void SetStage(Hediff h, int index)
    {
        var min = h.def.stages[index].minSeverity;
        if (h is Hediff_Level level) SetLevel(level, Mathf.Max(1, Mathf.CeilToInt(min)));
        // A severity of zero (a first stage) removes the hediff; the severity edit's own lowest is 1%.
        else SetSeverity(h, Mathf.Max(min, 0.01f), $"Moving {h.LabelCap} to {StageLabel(h.def, index)}");
    }

    /// <summary>
    ///     The stage the hediff is in: its label, or "Stage N" for an unlabeled one when there are several to tell apart.
    ///     A hediff with one unlabeled stage (or none) has nothing to show.
    /// </summary>
    private static string StageText(Hediff h)
    {
        if (h.CurStage is not { } stage) return "-";
        var index = h.CurStageIndex;
        return !stage.label.NullOrEmpty() || h.def.stages.Count > 1 ? StageLabel(h.def, index) : "";
    }

    /// <summary>
    ///     A stage's label, or "Stage N" without one. Vanilla repeats labels (blood loss has two "minor"), so a label
    ///     shared with another stage gets its number to tell them apart.
    /// </summary>
    private static string StageLabel(HediffDef def, int index)
    {
        var stages = def.stages;
        var label = stages[index].label;
        if (label.NullOrEmpty()) return $"Stage {index + 1}";
        var text = label.CapitalizeFirst();
        return stages.Count(s => s.label == label) > 1 ? $"{text} ({index + 1})" : text;
    }

    private static void OpenStageMenu(Hediff h)
    {
        var current = h.CurStageIndex;
        Find.WindowStack.Add(new FloatMenu([
            .. h.def.stages.Select((s, i) =>
                new FloatMenuOption(StageLabel(h.def, i), i == current ? null : () => SetStage(h, i)))
        ]));
    }

    private void DrawDetails(UIBranch b, Pawn pawn, Hediff h)
    {
        b.Div(d =>
            {
                // With more than one stage it can be changed; the stage is only where the severity falls. Not for a
                // level: its stages are its levels, which the slider below sets.
                if (h is not Hediff_Level && h.def.stages is { Count: > 1 } stages)
                    d.LabeledWidget("Stage", w => w.Button(StageLabel(h.def, h.CurStageIndex),
                            onClick: _ => OpenStageMenu(h), style: Box().Width(180f)),
                        labelWidth: StandardComponentSize.LabelSpacing_Default);

                if (HasSeverity(h))
                {
                    var edit = EditOf(h);
                    d.LabeledSlider(h is Hediff_Level ? "Level" : "Severity",
                        Mathf.Clamp(edit.Value, edit.Min, edit.Max), edit.Set, edit.Min, edit.Max,
                        formatValue: v => v + edit.Suffix);
                }

                d.LabeledWidget("Age (days)", w => w.InputNumber(h.ageTicks / GenDate.TicksPerDay,
                    v => h.ageTicks = v * GenDate.TicksPerDay));

                if (h is Hediff_Injury)
                    d.LabeledWidget("Body part", w => w.Button(h.Part?.LabelCap ?? "Whole body",
                            onClick: _ => OpenPartMenu(pawn, p => SetPart(h, p)), style: Box().Width(180f)),
                        labelWidth: StandardComponentSize.LabelSpacing_Default);

                if (h.TryGetComp<HediffComp_TendDuration>() is { } tend)
                {
                    d.LabeledCheckbox("Tended", tend.IsTended, v =>
                    {
                        if (v) h.Tended(1f, 1f);
                        else
                        {
                            tend.tendTicksLeft = -1;
                            tend.tendQuality = 0f;
                        }
                    });

                    var tendQual = 0f;
                    if (tend.IsTended) tendQual = tend.tendQuality;
                    d.LabeledSlider("Tend quality", Mathf.RoundToInt(tendQual * 100f), v => tend.tendQuality = v / 100f,
                        0, 100, formatValue: v => $"{v}%", disabled: !tend.IsTended,
                        onHover: r => { TooltipHandler.TipRegion(r, $"Disabled: {h.LabelCap} is not tended."); });
                }

                if (h.TryGetComp<HediffComp_GetsPermanent>() is { } permanent)
                    d.LabeledCheckbox("Permanent", permanent.IsPermanent, v => permanent.IsPermanent = v);

                if (h.Bleeding)
                    d.Text($"Bleeding: {h.BleedRate.ToStringPercent()} per day",
                        Box().TextColor(ColoredText.SubtleGrayColor));
            },
            style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(300f))
                .Padding(GenUI.GapSmall),
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); });
    }

    private void OpenTableOptions()
    {
        Find.WindowStack.Add(new FloatMenu([
            new FloatMenuOptionToggle("Show hidden hediffs", () => _showHidden, on => _showHidden = on)
        ]));
    }

    private static void OpenPartMenu(Pawn pawn, Action<BodyPartRecord?> pick)
    {
        List<FloatMenuOption> options =
        [
            new("Whole body".Colorize(ColoredText.SubtleGrayColor), () => pick(null)),
            .. pawn.RaceProps.body.AllParts.Select(part => new FloatMenuOption(part.LabelCap, () => pick(part)))
        ];
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void TendAll(Pawn pawn)
    {
        foreach (var h in pawn.health.hediffSet.hediffs.ToList())
            if (h.TendableNow(true))
                h.Tended(1f, 1f);
    }

    private void OpenTable(Pawn pawn, IEditorContext ctx)
    {
        BodyPartRecord? part = null;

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
            detailsSlot: (b, _, _) => b.Div(row =>
            {
                row.LabeledWidget("Body part", w => w.Button(part?.LabelCap ?? "Whole body",
                        onClick: _ => OpenPartMenu(pawn, p => part = p), style: Box().Width(180f)),
                    labelWidth: StandardComponentSize.LabelSpacing_Default);
            }, style: Column(GenUI.GapTiny).MarginTop(GenUI.GapSmall)),
            onRowHover: (r, def) => TooltipHandler.TipRegion(r, def.description),
            onApply: def =>
            {
                var added = HediffMaker.MakeHediff(def, pawn, part);
                // The hediff that was tried out is the one that is added.
                DeathGuard.Confirm(pawn, () => DeathGuard.CauseIfAdded(pawn, added), () =>
                {
                    pawn.health.AddHediff(added, part);
                    _selected = new System.WeakReference<Hediff>(added);
                }, $"Adding {CrumbInfo.Label(def)}");
            }));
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