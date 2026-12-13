using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The bills of a worktable, each with a button that drops what one run of it takes next to the table, asking which
///     items first when there is a choice (see <see cref="Window_BillIngredients" />).
/// </summary>
public class ThingSection_Bills() : SlottedSectionWorker<Thing>("Bills")
{
    private const int RowsVisible = 8;

    protected override Slot AttachTo => TabWorker.Of<ThingTab_General>().Bottom;

    public override bool ShowFor(object obj)
    {
        // Surgeries are bills too, on a pawn; those on a building are all of what it makes.
        return obj is Building { Spawned: true } and IBillGiver;
    }

    protected override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        b.Heading(Label);

        // A new list each time, as bills come and go; the table does not sort, so it keeps nothing by the list.
        List<Bill> bills = [.. ((IBillGiver)t).BillStack.Bills.Where(bill => bill is Bill_Production)];
        b.Table(bills,
            [
                TableColumn<Bill>.Text("Bill", bill => bill.LabelCap, TableColumnWidth.Fill(2f)),
                TableColumn<Bill>.Text("Ingredients", Ingredients, TableColumnWidth.Fill(3f), ColoredText.SubtleGrayColor),
                new TableColumn<Bill>("", (cell, bill) => cell.Button("Drop items", variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, onClick: _ => Drop(t, bill, ctx), id: "drop"))
                {
                    Width = TableColumnWidth.Fixed(100f)
                }
            ], rowKey: bill => bill.GetUniqueLoadID(), rowTooltip: Ingredients, emptyText: "No bills available",
            style: TableMaxRows(RowsVisible));
    }

    private static string Ingredients(Bill bill)
    {
        return bill.recipe.ingredients.Select(i => i.SummaryFor(bill.recipe)).ToCommaList();
    }

    private static void Drop(Thing table, Bill bill, IEditorContext ctx)
    {
        var slots = BillIngredients.Slots(bill);
        if (slots.All(s => s.Options.Count == 1))
            BillIngredients.Drop(table, bill, [.. slots.Select(s => s.Options[0])]);
        else
            Find.WindowStack.Add(new Window_BillIngredients(table, bill, ctx.Window));
    }
}
