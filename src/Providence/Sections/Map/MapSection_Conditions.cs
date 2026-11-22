using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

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
