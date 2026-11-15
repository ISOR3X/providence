using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class MapSection_Weather() : SectionWorker<Map>("Weather", SectionCategory.General)
{
    public override int Order => 10;

    public override bool ShowFor(object obj)
    {
        return obj is Map;
    }

    public override void DrawSectionContents(UIBranch b, Map t, IEditorContext ctx)
    {
        var manager = t.weatherManager;
        b.LabeledWidget("Weather", b2 => b2.Button(CrumbInfo.Label(manager.curWeather), onHover: r =>
            TooltipHandler.TipRegion(r, manager.curWeather.description),
            onClick: _ => Find.WindowStack.Add(new FloatMenu(DefDatabase<WeatherDef>.AllDefs
                .OrderBy(def => def.label).Select(def => new FloatMenuOption(CrumbInfo.Label(def),
                    () => manager.TransitionTo(def))).ToList())),
            style: Box().Width(180f)));
    }
}

/// <summary>The conditions in effect on the map (a heat wave, an eclipse...), which can be ended or added.</summary>
public class MapSection_Conditions() : SectionWorker<Map>("Conditions", SectionCategory.General)
{
    public override int Order => 20;

    public override bool ShowFor(object obj)
    {
        return obj is Map;
    }

    public override void DrawSectionContents(UIBranch b, Map t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            // b2.Div(chips =>
            // {
            //     var active = t.gameConditionManager.ActiveConditions;
            //     if (active.Count == 0) chips.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
            //     foreach (var condition in active.ToList()) DrawCondition(chips, condition);
            // }, style: Chips.Wrap);

            b2.Button("Add condition", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenTable(t, ctx), style: Box().SelfStart());
        }, style: Column(GenUI.GapSmall));
    }

    private static void DrawCondition(UIBranch b, GameCondition condition)
    {
        // b.Div(chip =>
        // {
        //     chip.Text(condition.LabelCap + " (" + (condition.Permanent
        //         ? "permanent"
        //         : condition.TicksLeft.ToStringTicksToPeriod()) + ")", Box().NoWrap());
        //     chip.Button("×", variant: ComponentVariant.Ghost, size: ComponentSize.Small,
        //         onClick: _ => condition.End(), id: "end");
        // }, r => Chips.Draw(r, condition.TooltipString), id: condition.GetUniqueLoadID(), style: Chips.Chip);
    }

    private static void OpenTable(Map map, IEditorContext ctx)
    {
        var days = 1;
        var permanent = false;

        Find.WindowStack.Add(new Window_Table<GameConditionDef>(
            DefDatabase<GameConditionDef>.AllDefsListForReading,
            [
                TableColumn<GameConditionDef>.Text("Condition", def => CrumbInfo.Label(def),
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<GameConditionDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Add condition",
            [new RowFilter_DefContentSource<GameConditionDef>()],
            CrumbInfo.Label,
            onRowHover: (r, def) => TooltipHandler.TipRegion(r, def.description),
            detailsSlot: (b, _, selected) => b.Div(row =>
            {
                row.LabeledWidget("Days", b2 => b2.InputNumber(days, v => days = v, 1, 60,
                    disabled: permanent), labelWidth: 50f);
                if (selected is { canBePermanent: true })
                    row.LabeledWidget("Permanent", b2 => b2.Checkbox(permanent, v => permanent = v),
                        labelWidth: 80f);
                else permanent = false;
            }, style: Row(GenUI.Gap).MarginTop(GenUI.GapSmall)),
            onApply: def => map.gameConditionManager.RegisterCondition(permanent
                ? GameConditionMaker.MakeConditionPermanent(def)
                : GameConditionMaker.MakeCondition(def, days * GenDate.TicksPerDay))));
    }
}

/// <summary>Fires a storyteller incident at the map, the way the dev menu's incident actions do.</summary>
public class MapSection_Incidents() : SectionWorker<Map>("Incidents", SectionCategory.General)
{
    public override int Order => 30;

    public override bool ShowFor(object obj)
    {
        return obj is Map;
    }

    public override void DrawSectionContents(UIBranch b, Map t, IEditorContext ctx)
    {
        b.Button("Fire incident...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => OpenTable(t, ctx), style: Box().SelfStart());
    }

    private static void OpenTable(Map map, IEditorContext ctx)
    {
        Find.WindowStack.Add(new Window_Table<IncidentDef>(
            [.. DefDatabase<IncidentDef>.AllDefs.Where(def => def.TargetAllowed(map)).OrderBy(def => def.label)],
            [
                TableColumn<IncidentDef>.Text("Incident", def => CrumbInfo.Label(def), TableColumnWidth.Fill(3f),
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<IncidentDef>.Text("Category", def => def.category?.LabelCap ?? "",
                    TableColumnWidth.Fixed(120f), ColoredText.SubtleGrayColor),
                TableColumn<IncidentDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Fire incident",
            [
                new RowFilter_DefContentSource<IncidentDef>(),
                new RowFilter_Property<IncidentDef>("Category", def => def.category?.LabelCap.ToString())
            ],
            CrumbInfo.Label,
            detailsSlot: (b, _, selected) => b.Text($"Selected: {(selected != null ? CrumbInfo.Label(selected) : "None")}",
                Box().SelfEnd().MarginTop(GenUI.GapSmall)),
            onRowHover: (r, def) => TooltipHandler.TipRegion(r, def.description),
            onApply: def => Fire(def, map)));
    }

    // Like the dev menu: forced, and with the storyteller's own points for the ones that scale.
    private static void Fire(IncidentDef def, Map map)
    {
        var parms = StorytellerUtility.DefaultParmsNow(def.category, map);
        parms.forced = true;
        if (def.pointsScaleable)
            parms = Find.Storyteller.storytellerComps
                .First(c => c is StorytellerComp_OnOffCycle || c is StorytellerComp_RandomMain)
                .GenerateParms(def.category, parms.target);

        if (!def.Worker.TryExecute(parms))
            Messages.Message($"{CrumbInfo.Label(def)} could not be fired here.", MessageTypeDefOf.RejectInput, false);
    }
}
