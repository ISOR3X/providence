using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_Hair() : PawnSection_StyleItem<HairDef>("Hair")
{
    public override int Order => 50;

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
        AppearanceUtility.TrySetHairFor(item, pawn);
    }
}
