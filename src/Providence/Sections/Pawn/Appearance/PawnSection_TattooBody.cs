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

public class PawnSection_TattooBody() : PawnSection_Tattoo("Body tattoo", TattooType.Body)
{
    protected override Vector3 PortraitOffset => Vector3.zero;
    protected override float PortraitZoom => 1f;

    protected override TattooDef Current(Pawn pawn)
    {
        return pawn.style.BodyTattoo;
    }
}
