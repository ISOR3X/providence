using RimWorld;
using Verse;

public class PawnSection_TattooFace() : PawnSection_Tattoo("Face tattoo", TattooType.Face)
{
    protected override TattooDef Current(Pawn pawn)
    {
        return pawn.style.FaceTattoo;
    }
}