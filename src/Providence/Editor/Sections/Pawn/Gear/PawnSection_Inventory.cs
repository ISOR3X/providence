using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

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

    protected override void Delete(Pawn pawn, Thing thing)
    {
        pawn.inventory.innerContainer.Remove(thing);
        thing.Destroy();
    }

    protected override void DrawActions(UIBranch b, Pawn pawn, List<Thing> things, IEditorContext ctx)
    {
    }
}
