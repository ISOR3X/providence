using Providence.Components;
using RimWorld;
using Verse;
using Verse.ProfilerUI;
using VSE;
using VSE.Expertise;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence.Compat.VSE;

/// <summary>
///     The expertise of Vanilla Skills Expanded, as chips like the traits of a pawn: hover for what it does, the cross
///     takes it away, and Add opens a table of every expertise. Goes at the bottom of the pawn's tab, under a heading
///     of its own.
/// </summary>
[RequiresMod("vanillaexpanded.skills")]
public class PawnSection_Expertise() : ModSectionWorker<Pawn>("Expertise")
{
    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { skills: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        var tracker = pawn.Expertise();

        b.Heading(Label);
        b.Div(chips =>
            {
                if (tracker.AllExpertise.Count == 0)
                    chips.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));

                foreach (var record in tracker.AllExpertise.ToList())
                    chips.Chip($"{record.def.LabelCap} ({record.Level})", onClose: _ => Remove(tracker, record),
                        onHover: r => TooltipHandler.TipRegion(r, record.FullDescription()));
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap().AlignContent(TaffyAlignContent.FlexStart),
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); });
        b.Button("Add expertise...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => OpenTable(tracker, ctx), style: Box().SelfStart());
    }

    private static void Remove(ExpertiseTracker tracker, ExpertiseRecord record)
    {
        tracker.AllExpertise.Remove(record);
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
                TableColumns.DefLabel<ExpertiseDef>("Expertise", TableColumnWidth.Fill(1f)),
                TableColumn<ExpertiseDef>.Text("Skill", d => d.skill?.LabelCap.ToString() ?? "-",
                    TableColumnWidth.Fixed(120f), comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumns.Source<ExpertiseDef>(d => d, width: TableColumnWidth.Fill(1f))
            ],
            ctx.Window,
            "Add expertise",
            [
                new RowFilter_DefContentSource<ExpertiseDef>(),
                new RowFilter_Property<ExpertiseDef>("Skill", d => d.skill?.LabelCap.ToString() ?? "-")
            ],
            searchText: d => d.LabelCap.ToString(),
            onRowHover: (rect, d) => TooltipHandler.TipRegion(rect,
                $"{d.LabelCap.AsTipTitle()}\n{d.description}\n\n{d.Effects(1, "  - ")}"),
            onApply: d =>
            {
                if (tracker.AllExpertise.Any(e => e.def == d)) return;
                tracker.AddExpertise(d);
                ClearStatCaches();
            }));
    }
}
