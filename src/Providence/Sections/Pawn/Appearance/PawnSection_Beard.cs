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

public class PawnSection_Beard() : PawnSection_StyleItem<BeardDef>("Beard")
{
    public override int Order => 60;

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
        AppearanceUtility.TrySetBeardFor(item, pawn);
    }
}
