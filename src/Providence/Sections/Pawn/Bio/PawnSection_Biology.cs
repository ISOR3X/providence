using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>What the pawn's health, mood and so on say right now, as on the inspect pane.</summary>
public class PawnSection_Info() : SectionWorker<Pawn>("Info", SectionCategory.General)
{
    private static readonly Style WidgetStyle = Box().Size(93f, 16f).FlexNone();

    public override bool ShowFor(object obj)
    {
        return obj is Pawn;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            b2.Div(row =>
            {
                Widget(row, InspectPaneFiller.DrawHealth, t, "health");
                if (t.IsGhoul && t.needs?.food != null) Widget(row, InspectPaneFiller.DrawHunger, t, "mood");
                else Widget(row, InspectPaneFiller.DrawMood, t, "mood");
                if (t is { timetable: not null, IsPrisonerOfColony: false })
                    Widget(row, InspectPaneFiller.DrawTimetableSetting, t, "timetable");
                if (t.needs?.energy != null) Widget(row, InspectPaneFiller.DrawMechEnergy, t, "energy");
            }, style: Row(new TaffyAxes(GenUI.GapSmall, GenUI.GapTiny)).FlexWrap());
            b2.Text(InspectString(t));
        }, style: Column(GenUI.GapTiny));
    }

    private static void Widget(UIBranch b, Action<WidgetRow, Pawn> draw, Pawn pawn, string id)
    {
        b.Div(draw: r => draw(new WidgetRow(r.x, r.y), pawn), style: WidgetStyle, id: id);
    }

    private static string InspectString(Pawn pawn)
    {
        var text = pawn.GetInspectString();
        var low = pawn.GetInspectStringLowPriority();
        if (low.NullOrEmpty()) return text;
        return text.NullOrEmpty() ? low : text.TrimEndNewlines() + "\n" + low;
    }
}

/// <summary>Shown, not changed: the life stage follows from the age.</summary>
public class PawnSection_Lifestage() : SectionWorker<Pawn>("Life stage", SectionCategory.General)
{
    public override int Order => 40;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { ageTracker: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var stage = t.DevelopmentalStage;
        b.LabeledWidget("Life stage",
            b2 =>
            {
                b2.Button(stage.ToString().ReadableCamelCase(), stage.Icon().Texture, disabled: true,
                    style: Box().Width(StandardComponentSize.ButtonWidth_Default));
            }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }
}

public class PawnSection_Xenotype() : SectionWorker<Pawn>("Xenotype", SectionCategory.General)
{
    public override int Order => 50;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.BiotechActive && obj is Pawn { genes: not null } p && p.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.LabeledWidget("Xenotype", b2 => b2.Button(t.genes.XenotypeLabelCap, t.genes.XenotypeIcon,
            onClick: _ => OpenTable(t, ctx), style: Box().Width(180f)), labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    private static void OpenTable(Pawn pawn, IEditorContext ctx)
    {
        Find.WindowStack.Add(new Window_Table<XenotypeDef>(
            DefDatabase<XenotypeDef>.AllDefsListForReading,
            [
                new TableColumn<XenotypeDef>("", (cell, def) => cell.Icon(def.Icon))
                    { Width = TableColumnWidth.Fixed(28f) },
                TableColumn<XenotypeDef>.Text("Xenotype", def => def.LabelCap,
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<XenotypeDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Xenotype",
            [new RowFilter_DefContentSource<XenotypeDef>()],
            def => def.LabelCap,
            () => pawn.genes.Xenotype,
            (b, current, selected) => b.Div(labels =>
            {
                labels.Text($"Current: {current?.LabelCap ?? pawn.genes.XenotypeLabelCap}"
                    .Colorize(ColoredText.SubtleGrayColor));
                labels.Text($"New: {selected?.LabelCap ?? "None".Colorize(ColoredText.SubtleGrayColor)}");
            }, style: Column().SelfEnd().Width(200f).MarginTop(GenUI.GapSmall)),
            (r, def) => TooltipHandler.TipRegion(r, def.description),
            onApply: def => pawn.genes.SetXenotype(def)));
    }
}