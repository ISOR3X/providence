using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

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

    protected override void Delete(Pawn pawn, Thing thing)
    {
        // Out of the tracker first, so it tells the pawn it is no longer worn (the look, the abilities).
        pawn.apparel.Remove((Apparel)thing);
        thing.Destroy();
    }

    protected override IEnumerable<TableColumn<Thing>> ExtraColumns(IEditorContext ctx)
    {
        yield return new TableColumn<Thing>("Tainted", (b, t) =>
        {
            if (t is Apparel a) b.Checkbox(a.WornByCorpse, v => a.WornByCorpse = v);
        })
        {
            Width = TableColumnWidth.Fixed(84f),
            Align = TableCellAlign.Center
        };
    }

    protected override void DrawActions(UIBranch b, Pawn pawn, List<Thing> things, IEditorContext ctx)
    {
        var tainted = things.OfType<Apparel>().Where(a => a.WornByCorpse).ToList();
        b.Button("Clean all", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => tainted.ForEach(a => a.WornByCorpse = false), disabled: tainted.Count == 0, id: "clean")
            .Tooltip(() => "Clears the tainted mark of every piece.");
        b.Button("Pick", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => Find.WindowStack.Add(new Window_ApparelPickerDirect(pawn, ctx)));
        b.Button("Pick (draft)", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => Find.WindowStack.Add(new Window_ApparelPicker(pawn, ctx)));
    }
}
