using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using VSE;
using VSE.Expertise;
using VSE.Passions;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence.Compat.VSE;

/// <summary>
///     The expertise of a pawn, laid out like its skills: the level as a number over a bar, and a cross that takes the
///     expertise away. Add opens a table of every expertise there is. Presets give the pawn all of them, none, or those
///     of the skills that are high enough and have a passion. Goes at the bottom of the pawn's tab, under a heading of
///     its own.
/// </summary>
[RequiresMod("vanillaexpanded.skills")]
public class PawnSection_Expertise() : SlottedSectionWorker<Pawn>("Expertise")
{
    private const float RowHeight = 24f;

    /// <summary>The highest level an expertise has; <c>ExpertiseRecord.Learn</c> stops at it.</summary>
    private const int MaxLevel = 20;

    protected override Slot AttachTo => TabWorker.Of<PawnTab_General>().Bottom;

    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { skills: not null };
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        var tracker = pawn.Expertise();

        b.Heading(Label);
        b.Div(b2 =>
        {
            if (tracker.AllExpertise.Count == 0)
                b2.Text("None",
                    Box().TextColor(ColoredText.SubtleGrayColor).Height(StandardComponentSize.ButtonHeight_Default));

            foreach (var record in tracker.AllExpertise.ToList()) DrawExpertise(b2, tracker, record);
        }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapSmall).GridCols(TrackSizingFunction.AutoFill(240f)).MaxHeight(
            (RowHeight + GenUI.GapTiny) * 4 - GenUI.GapTiny).OverflowAuto());
        b.Div(b2 =>
        {
            b2.Button("Add expertise...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenTable(tracker, ctx));
            b2.Button("Presets", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => Find.WindowStack.Add(new FloatMenu(Presets(pawn, tracker))));
        }, style: Row(GenUI.GapTiny).SelfStart());
    }

    private static void DrawExpertise(UIBranch b, ExpertiseTracker tracker, ExpertiseRecord record)
    {
        b.FormField(record.def.LabelCap, b2 =>
            {
                b2.InputNumber(record.Level, v => SetLevel(record, v), 0, MaxLevel,
                    variant: ComponentVariant.Ghost,
                    style: Box().Flex1().Height(RowHeight))
                    .Paint(r => Widgets.FillableBar(r, record.Level / (float)MaxLevel,
                        SkillUI.SkillBarFillTex, InspectPaneFiller.HealthTex, false));
                b2.Button("×", variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                    style: Box().Width(20f).Padding(0f).TextColor(ColoredText.SubtleGrayColor),
                    onClick: _ => SetActive(tracker, record.def, false));
            }, labelWidth: 120f)
            .OnHover(Widgets.DrawHighlight).Tooltip(() => record.FullDescription());
    }

    private static ExpertiseRecord? RecordOf(ExpertiseTracker tracker, ExpertiseDef def)
    {
        return tracker.AllExpertise.FirstOrDefault(r => r.def == def);
    }

    private static void SetActive(ExpertiseTracker tracker, ExpertiseDef def, bool active)
    {
        if (active)
        {
            if (RecordOf(tracker, def) == null) tracker.AddExpertise(def);
        }
        else
        {
            tracker.AllExpertise.RemoveAll(r => r.def == def);
        }

        ClearStatCaches();
    }

    private static void SetLevel(ExpertiseRecord record, int level)
    {
        level = Mathf.Clamp(level, 0, MaxLevel);
        if (record.Level == level) return;
        record.Level = level;
        // Progress towards the next level belongs to the level it was made for.
        record.XpRequiredForLevelUp = SkillRecord.XpRequiredToLevelUpFrom(level);
        record.XpSinceLastLevel = 0f;
        ClearStatCaches();
    }

    /// <summary>The stats an expertise changes are cached, so what it gives only shows once they are cleared.</summary>
    private static void ClearStatCaches()
    {
        foreach (var stat in DefDatabase<StatDef>.AllDefsListForReading) stat.Worker.TryClearCache();
    }

    private static void OpenTable(ExpertiseTracker tracker, IEditorContext ctx)
    {
        Find.WindowStack.Add(new Window_Table<ExpertiseDef>(
            [.. DefDatabase<ExpertiseDef>.AllDefs],
            [
                TableColumns.DefLabel<ExpertiseDef>("Expertise", TableColumnWidth.Fill()),
                TableColumn<ExpertiseDef>.Text("Skill", d => d.skill?.LabelCap.ToString() ?? "-",
                    TableColumnWidth.Fixed(120f), comparison: StringComparison.CurrentCultureIgnoreCase,
                    sortable: true),
                TableColumns.Source<ExpertiseDef>(d => d, width: TableColumnWidth.Fill())
            ],
            ctx.Window,
            "Add expertise",
            [
                new RowFilter_DefContentSource<ExpertiseDef>(),
                new RowFilter_Property<ExpertiseDef>("Skill", d => d.skill?.LabelCap.ToString() ?? "-"),
                new RowFilter_Toggle<ExpertiseDef>("Only new", d => RecordOf(tracker, d) == null,
                    "Only the expertise the pawn does not have yet.")
            ],
            searchText: d => d.LabelCap.ToString(),
            rowTooltip: d => $"{d.LabelCap.AsTipTitle()}\n{d.description}\n\n{d.Effects(1, "  - ")}",
            onApply: d => SetActive(tracker, d, true),
            isOwned: d => RecordOf(tracker, d) != null));
    }

    private static List<FloatMenuOption> Presets(Pawn pawn, ExpertiseTracker tracker)
    {
        return
        [
            new FloatMenuOption("No expertise", () => Each(_ => false)),
            new FloatMenuOption("All expertise", () => Each(_ => true)),
            new FloatMenuOption($"All expertise (level {MaxLevel})", () => Each(_ => true, true)),
            new FloatMenuOption("Where the skill is high enough and has a passion", () => Each(Qualifies)),
            new FloatMenuOption($"Where the skill is high enough and has a passion (level {MaxLevel})",
                () => Each(Qualifies, true))
        ];

        // The pawn has exactly the expertise that pass; those it gets here are given the top level if asked.
        void Each(Func<ExpertiseDef, bool> active, bool maxLevel = false)
        {
            foreach (var def in DefDatabase<ExpertiseDef>.AllDefs)
            {
                var on = active(def);
                SetActive(tracker, def, on);
                if (on && maxLevel) SetLevel(RecordOf(tracker, def)!, MaxLevel);
            }
        }

        // What VSE asks of a skill to get an expertise in it (the level is a setting of the mod).
        bool Qualifies(ExpertiseDef d)
        {
            return d.skill != null && pawn.skills.GetSkill(d.skill) is { } s &&
                   s.Level >= SkillsMod.Settings.LevelToGetExpertise && !PassionManager.PassionToDef(s.passion).isBad;
        }
    }
}