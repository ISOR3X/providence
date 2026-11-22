using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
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
}
