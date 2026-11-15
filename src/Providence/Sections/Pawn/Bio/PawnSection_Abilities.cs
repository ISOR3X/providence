using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Verse.ProfilerUI;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     The abilities the pawn shows on its character card as icons (hover for the description, click for the info
///     card, the cross takes the ability away) and an Add button that opens a table of every ability.
/// </summary>
public class PawnSection_Abilities() : SectionWorker<Pawn>("Abilities", SectionCategory.General)
{
    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { abilities: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            b2.Div(b3 =>
            {
                var abilities = t.abilities.AllAbilitiesForReading.Where(a => a.def.showOnCharacterCard)
                    .OrderBy(a => a.def.level).ThenBy(a => a.def.EntropyGain).ToList();
                if (abilities.Count == 0) b3.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));

                foreach (var ability in abilities)
                    b3.Chip(icon: ability.def.uiIcon, onHover: r =>
                    {
                        TooltipHandler.TipRegion(r,
                            ability.Tooltip + "\n\n" +
                            "ClickToLearnMore".Translate().Colorize(ColoredText.SubtleGrayColor));
                    }, onClick: _ => Find.WindowStack.Add(new Dialog_InfoCard(ability.def)), onClose: _ => t.abilities.RemoveAbility(ability.def), size: ComponentSize.Large);
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap().ItemsStart().MinHeight(60f + GenUI.GapTiny * 3), draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground); });

            b2.Button("Add ability", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenTable(t, ctx), style: Box().SelfStart());
        }, style: Column(GenUI.GapTiny).HeightFull());
    }

    private static void OpenTable(Pawn pawn, IEditorContext ctx)
    {
        Find.WindowStack.Add(new Window_Table<AbilityDef>(
            DefDatabase<AbilityDef>.AllDefsListForReading,
            [
                new TableColumn<AbilityDef>("", (cell, def) => cell.Icon(def.uiIcon))
                    { Width = TableColumnWidth.Fixed(28f) },
                TableColumn<AbilityDef>.Text("Ability", def => def.LabelCap,
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<AbilityDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Add ability",
            [
                new RowFilter_DefContentSource<AbilityDef>(),
                new RowFilter_Property<AbilityDef>("Level", def => def.level > 0 ? def.level.ToString() : null),
                new RowFilter_Property<AbilityDef>("Group", def => def.groupDef?.LabelCap.ToString())
            ],
            def => def.LabelCap,
            onRowHover: (r, def) => TooltipHandler.TipRegion(r, def.GetTooltip(pawn)),
            detailsSlot: (b, _, selected) => b.Text($"Selected: {selected?.LabelCap ?? "None"}",
                Box().SelfEnd().MarginTop(GenUI.GapSmall)),
            onApply: def =>
            {
                if (pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def);
            }));
    }
}