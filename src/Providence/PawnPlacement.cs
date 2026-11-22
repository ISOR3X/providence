using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Providence;

/// <summary>
///     Where a pawn can be put, and putting it there: the world pawns, a caravan, the starting pawns of the scenario
///     editor. (The map is separate, since it needs a cell to be picked: see <c>PawnSection_Info</c>.) A pawn is taken
///     out of wherever it is first, so it is never in two places.
/// </summary>
public static class PawnPlacement
{
    public static bool IsStartingPawn(Pawn pawn)
    {
        return Find.GameInitData?.startingAndOptionalPawns.Contains(pawn) == true;
    }

    /// <summary>The caravans of the player that the pawn is not in.</summary>
    public static IEnumerable<Caravan> OtherCaravans(Pawn pawn)
    {
        return Find.WorldObjects?.Caravans.Where(c => c.IsPlayerControlled && !c.ContainsPawn(pawn)) ?? [];
    }

    public static bool CanBecomeWorldPawn(Pawn pawn)
    {
        return Current.Game != null && Find.WorldPawns != null &&
               (!Find.WorldPawns.Contains(pawn) || pawn.GetCaravan() != null) &&
               !pawn.Destroyed && !pawn.Discarded;
    }

    public static bool CanBecomeStartingPawn(Pawn pawn)
    {
        return Find.GameInitData != null && !IsStartingPawn(pawn) && !pawn.Dead && !pawn.Destroyed;
    }

    public static bool CanJoinCaravan(Pawn pawn)
    {
        return !pawn.Dead && !pawn.Destroyed && OtherCaravans(pawn).Any();
    }

    public static void MakeWorldPawn(Pawn pawn)
    {
        TakeOut(pawn);
        PersistenceUtility.AddToWorldPawns(pawn);
    }

    public static void MakeStartingPawn(Pawn pawn)
    {
        TakeOut(pawn);
        Find.GameInitData.startingAndOptionalPawns.Add(pawn);
    }

    public static void JoinCaravan(Pawn pawn, Caravan caravan)
    {
        // A caravan's pawns are world pawns too, and the caravan keeps its own list: take it out of the other places,
        // but leave the world pawns alone. AddPawn takes it off the map itself.
        TakeOut(pawn, keepInWorldPawns: true);
        caravan.AddPawn(pawn, true);
    }

    /// <summary>Takes the pawn out of the map, caravan, world pawns or starting pawns it is in.</summary>
    public static void TakeOut(Pawn pawn, bool keepInWorldPawns = false)
    {
        if (pawn.Spawned) pawn.DeSpawn();
        pawn.GetCaravan()?.RemovePawn(pawn);
        pawn.holdingOwner?.Remove(pawn);
        Find.GameInitData?.startingAndOptionalPawns.Remove(pawn);
        if (!keepInWorldPawns && Find.WorldPawns?.Contains(pawn) == true) Find.WorldPawns.RemovePawn(pawn);
    }
}
