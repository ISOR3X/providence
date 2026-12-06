using Providence;
using RimWorld;
using Verse;

public class PawnSection_Beard() : PawnSection_StyleItem<BeardDef>("Beard")
{
    protected override string? UnavailableReason(Pawn pawn)
    {
        if (pawn.style.CanWantBeard) return null;
        var name = pawn.LabelShortCap;
        return pawn.DevelopmentalStage.Adult()
            ? $"{name} cannot grow a beard."
            : $"{name} is too young to have a beard.";
    }

    protected override List<BeardDef> AllItems()
    {
        return DefDatabase<BeardDef>.AllDefsListForReading;
    }

    protected override BeardDef Current(Pawn pawn)
    {
        return pawn.style.beardDef;
    }

    protected override void Set(BeardDef item, Pawn pawn)
    {
        PawnAppearance.TrySetBeardFor(item, pawn);
    }
}