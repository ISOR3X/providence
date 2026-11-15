using Providence;
using Providence.Components;
using RimWorld;
using Verse;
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
            b2.Div(chips =>
            {
                var abilities = t.abilities.AllAbilitiesForReading.Where(a => a.def.showOnCharacterCard)
                    .OrderBy(a => a.def.level).ThenBy(a => a.def.EntropyGain).ToList();
                if (abilities.Count == 0) chips.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));

                foreach (var ability in abilities) DrawAbility(chips, t, ability);
            }, style: Chips.Wrap);

            b2.Button("Add ability", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenTable(t, ctx), style: Box().SelfStart());
        }, style: Column(GenUI.GapSmall));
    }

    private static void DrawAbility(UIBranch b, Pawn pawn, Ability ability)
    {
        var def = ability.def;
        b.Div(chip =>
        {
            chip.Div(draw: r =>
            {
                if (Widgets.ButtonInvisible(r)) Find.WindowStack.Add(new Dialog_InfoCard(def));
            }, builder: icon => icon.Icon(def.uiIcon, size: ComponentSize.Large), style: Box().Height(Chips.Height));
            chip.Button("×", variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                onClick: _ => pawn.abilities.RemoveAbility(def), id: "remove");
        }, r => Chips.Draw(r, ability.Tooltip + "\n\n" +
                              "ClickToLearnMore".Translate().Colorize(ColoredText.SubtleGrayColor)),
            id: def.defName, style: Chips.Chip);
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
