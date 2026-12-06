using RimWorld;
using UnityEngine;
using Verse;

public class PawnSection_TattooBody() : PawnSection_Tattoo("Body tattoo", TattooType.Body)
{
    protected override Vector3 PortraitOffset => Vector3.zero;
    protected override float PortraitZoom => 1f;

    protected override TattooDef Current(Pawn pawn)
    {
        return pawn.style.BodyTattoo;
    }
}