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

public abstract class PawnSection_Tattoo(string label, TattooType type) : PawnSection_StyleItem<TattooDef>(label)
{
    protected override bool PortraitShowsClothes => false;

    public override bool ShowFor(object obj)
    {
        return base.ShowFor(obj) && ModsConfig.IdeologyActive;
    }

    protected override List<TattooDef> AllItems()
    {
        return [.. DefDatabase<TattooDef>.AllDefsListForReading.Where(t => t.tattooType == type)];
    }

    protected override void Set(TattooDef item, Pawn pawn)
    {
        AppearanceUtility.TrySetTattooFor(item, pawn);
    }

    // Tattoos have their own ink color, which the hair color would only get in the way of.
    protected override Color IconColor(Pawn pawn)
    {
        return Color.white;
    }
}
