using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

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

    protected override void Delete(Pawn pawn, Thing thing)
    {
        pawn.equipment.DestroyEquipment((ThingWithComps)thing);
    }

    protected override void DrawActions(UIBranch b, Pawn pawn, List<Thing> things, IEditorContext ctx)
    {
    }
}
