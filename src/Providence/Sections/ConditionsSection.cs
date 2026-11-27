using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The conditions in effect (a heat wave, an eclipse...), which can be ended or added. Subclasses say whose
///     condition manager is edited: a map's, or the world's, whose conditions apply to every map.
/// </summary>
public abstract class ConditionsSection<T>() : SectionWorker<T>("Conditions", SectionCategory.General)
    where T : class
{
    public override int Order => 20;

    protected abstract GameConditionManager Manager(T source);

    /// <summary>Whether the condition can be added here.</summary>
    protected virtual bool CanAdd(GameConditionDef def)
    {
        return true;
    }

    public override void DrawSectionContents(UIBranch b, T t, IEditorContext ctx)
    {
        var manager = Manager(t);
        b.Div(b2 =>
        {
            b2.Div(chips =>
            {
                var active = manager.ActiveConditions;
                if (active.Count == 0) chips.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
                // A copy: ending one removes it from the list.
                foreach (var condition in active.ToList()) DrawCondition(chips, condition);
            }, style: Row(GenUI.GapTiny).FlexWrap());

            b2.Button("Add condition", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenTable(manager, ctx), style: Box().SelfStart());
        }, style: Column(GenUI.GapSmall));
    }

    private static void DrawCondition(UIBranch b, GameCondition condition)
    {
        var left = condition.Permanent ? "permanent" : condition.TicksLeft.ToStringTicksToPeriod();
        b.Chip($"{condition.LabelCap} ({left})", onClose: _ => condition.End())
            .Tooltip(() => condition.TooltipString);
    }

    private void OpenTable(GameConditionManager manager, IEditorContext ctx)
    {
        var days = 1;
        var permanent = false;

        Find.WindowStack.Add(new Window_Table<GameConditionDef>(
            [.. DefDatabase<GameConditionDef>.AllDefs.Where(CanAdd)],
            [
                TableColumns.DefLabel<GameConditionDef>("Condition"),
                TableColumns.Source<GameConditionDef>(def => def)
            ],
            ctx.Window,
            "Add condition",
            [new RowFilter_DefContentSource<GameConditionDef>()],
            CrumbInfo.Label,
            rowTooltip: def => def.description,
            detailsSlot: (b, _, selected) => b.Div(row =>
            {
                row.LabeledWidget("Days", b2 => b2.InputNumber(days, v => days = v, 1, 60,
                    disabled: permanent), labelWidth: 50f);
                if (selected is { canBePermanent: true })
                    row.LabeledWidget("Permanent", b2 => b2.Checkbox(permanent, v => permanent = v),
                        labelWidth: 80f);
                else permanent = false;
            }, style: Row(GenUI.Gap).MarginTop(GenUI.GapSmall)),
            onApply: def => manager.RegisterCondition(permanent
                ? GameConditionMaker.MakeConditionPermanent(def)
                : GameConditionMaker.MakeCondition(def, days * GenDate.TicksPerDay))));
    }
}
