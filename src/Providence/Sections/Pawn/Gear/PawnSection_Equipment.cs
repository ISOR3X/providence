using Providence;
using Verse;
using Void;

public class PawnSection_Equipment() : PawnSection_Things("Equipment", "Add equipment")
{
    protected override IEnumerable<Thing> Things(Pawn pawn)
    {
        return pawn.equipment?.AllEquipmentListForReading ?? [];
    }

    protected override void OpenAdd(Pawn pawn, IEditorContext ctx)
    {
        PawnGear.OpenEquipment(pawn, ctx);
    }

    protected override void Delete(Pawn pawn, Thing thing)
    {
        pawn.equipment.DestroyEquipment((ThingWithComps)thing);
    }

    protected override void DrawActions(UIBranch b, Pawn pawn, List<Thing> things, IEditorContext ctx)
    {
    }
}