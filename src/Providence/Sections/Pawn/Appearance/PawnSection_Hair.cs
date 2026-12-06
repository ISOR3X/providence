using Providence;
using RimWorld;
using Verse;

public class PawnSection_Hair() : PawnSection_StyleItem<HairDef>("Hair")
{
    protected override List<HairDef> AllItems()
    {
        return DefDatabase<HairDef>.AllDefsListForReading;
    }

    protected override HairDef Current(Pawn pawn)
    {
        return pawn.story.hairDef;
    }

    protected override void Set(HairDef item, Pawn pawn)
    {
        PawnAppearance.TrySetHairFor(item, pawn);
    }
}