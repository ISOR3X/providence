using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     A pawn's things in a table: icon, label, material, quality and mass, and a View button that navigates to the
///     thing. An Add button under the table opens a table of what can be given to the pawn.
/// </summary>
public abstract class PawnSection_Things(string label, string addLabel)
    : SectionWorker<Pawn>(label, SectionCategory.Gear)
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 8;

    // The selected thing is only remembered (weakly), and counts as nothing selected once it is not in the pawn's list.
    // Each of the three sections (inventory, equipment, apparel) is its own instance, so has its own.
    private System.WeakReference<Thing>? _selected;

    protected abstract IEnumerable<Thing> Things(Pawn pawn);

    protected abstract void OpenAdd(Pawn pawn, IEditorContext ctx);

    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        // A new list each frame, so the table is not sortable: it would forget its order at every one of them.
        var things = Things(t).ToList();
        var selected = _selected != null && _selected.TryGetTarget(out var s) && things.Contains(s) ? s : null;

        b.Div(b2 =>
        {
            if (things.Count == 0) b2.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
            else
                b2.Table(things, GetColumns(ctx), RowHeight, RowsVisible, thing => thing.ThingID,
                    highlightRow: thing => thing == selected,
                    onRowClick: thing => _selected = thing == selected ? null : new System.WeakReference<Thing>(thing),
                    onRowHover: (r, thing) => TooltipHandler.TipRegion(r, thing.GetTooltip()));

            b2.Button(addLabel, variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenAdd(t, ctx), style: Box().SelfStart());

            b2.Collapsible("Selected: ".Colorize(ColoredText.SubtleGrayColor) + (selected != null ? selected.LabelCap : "None"),
                b3 =>
                {
                    if (selected != null) ThingPanel.Draw(b3, selected, ctx);
                }, disabled: selected == null);
        }, style: Column(GenUI.GapSmall));
    }

    private static IReadOnlyList<TableColumn<Thing>> GetColumns(IEditorContext ctx)
    {
        return
        [
            new TableColumn<Thing>("", (cell, thing) => cell.Div(draw: r => Widgets.ThingIcon(r, thing),
                style: Box().Size(GenUI.SmallIconSize, GenUI.SmallIconSize).Shrink(0f)))
                { Width = TableColumnWidth.Fixed(36f) },
            TableColumn<Thing>.Text("Label", thing => thing.LabelCap, TableColumnWidth.Fill(4f), align: TableCellAlign.Start),
            TableColumn<Thing>.Text("Material", thing => thing.Stuff?.LabelCap ?? "-", TableColumnWidth.Fill(3f),
                ColoredText.SubtleGrayColor),
            TableColumn<Thing>.Text("Quality",
                thing => thing.TryGetQuality(out var q) ? q.GetLabel().CapitalizeFirst() : "-",
                TableColumnWidth.Fill(1f), ColoredText.SubtleGrayColor),
            TableColumn<Thing>.Text("Mass", thing => (thing.GetStatValue(StatDefOf.Mass) * thing.stackCount)
                .ToStringMass(), TableColumnWidth.Fill(1f), ColoredText.SubtleGrayColor),
            new TableColumn<Thing>("", (cell, thing) => cell.Button("View", variant: ComponentVariant.Soft,
                size: ComponentSize.Small, onClick: _ => ctx.Navigate(thing), id: "view"))
                { Width = TableColumnWidth.Fixed(64f) }
        ];
    }
}

public class PawnSection_Inventory() : PawnSection_Things("Inventory", "Add item")
{
    public override int Order => 30;

    protected override IEnumerable<Thing> Things(Pawn pawn)
    {
        return pawn.inventory?.innerContainer ?? [];
    }

    protected override void OpenAdd(Pawn pawn, IEditorContext ctx)
    {
        PawnGear.OpenInventory(pawn, ctx);
    }
}

public class PawnSection_Equipment() : PawnSection_Things("Equipment", "Add equipment")
{
    public override int Order => 10;

    protected override IEnumerable<Thing> Things(Pawn pawn)
    {
        return pawn.equipment?.AllEquipmentListForReading ?? [];
    }

    protected override void OpenAdd(Pawn pawn, IEditorContext ctx)
    {
        PawnGear.OpenEquipment(pawn, ctx);
    }
}

public class PawnSection_Apparel() : PawnSection_Things("Apparel", "Add apparel")
{
    public override int Order => 20;

    protected override IEnumerable<Thing> Things(Pawn pawn)
    {
        return pawn.apparel?.WornApparel ?? [];
    }

    protected override void OpenAdd(Pawn pawn, IEditorContext ctx)
    {
        PawnGear.OpenApparel(pawn, ctx);
    }
}
