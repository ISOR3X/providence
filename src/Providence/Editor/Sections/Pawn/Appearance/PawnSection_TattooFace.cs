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

public class PawnSection_TattooFace() : PawnSection_Tattoo("Face tattoo", TattooType.Face)
{
    protected override TattooDef Current(Pawn pawn)
    {
        return pawn.style.FaceTattoo;
    }
}
