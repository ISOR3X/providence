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
    // The Create character page has one list, startingAndOptionalPawns, and the scenario's fixed number of starting
    // pawns: the first that many are "selected" and go to the map, the rest are "left behind" and become world pawns.
    // There is no flag on the pawn; its place in the list is all there is. Beside the list the game keeps each pawn's
    // possessions, which the page and the game start look up without checking, and a generation request per place in the
    // list, which "Randomize" uses: whatever changes the list has to keep both in step.

    /// <summary>How many of the list's first pawns are the selected ones (all of them before the page has set it).</summary>
    public static int SelectedCount(GameInitData init)
    {
        return init.startingPawnCount < 0 ? init.startingAndOptionalPawns.Count : init.startingPawnCount;
    }

    public static bool IsStartingPawn(Pawn pawn)
    {
        return Find.GameInitData?.startingAndOptionalPawns.Contains(pawn) == true;
    }

    /// <summary>Whether the pawn is in the starting pawns list, and which half; null when it is not in it.</summary>
    private static bool? IsSelected(Pawn pawn)
    {
        var init = Find.GameInitData;
        var index = init?.startingAndOptionalPawns.IndexOf(pawn) ?? -1;
        if (index < 0) return null;
        return index < SelectedCount(init!);
    }

    /// <summary>The caravans of the player that the pawn is not in.</summary>
    public static IEnumerable<Caravan> OtherCaravans(Pawn pawn)
    {
        return Find.WorldObjects?.Caravans.Where(c => c.IsPlayerControlled && !c.ContainsPawn(pawn)) ?? [];
    }

    /// <summary>
    ///     A starting pawn cannot leave if the page would be left short: it indexes the list by the scenario's number of
    ///     starting pawns, and fails when there are fewer.
    /// </summary>
    public static bool CanLeave(Pawn pawn)
    {
        var init = Find.GameInitData;
        return init == null || !IsStartingPawn(pawn) || init.startingAndOptionalPawns.Count > SelectedCount(init);
    }

    public static bool CanBecomeWorldPawn(Pawn pawn)
    {
        return Current.Game != null && Find.WorldPawns != null &&
               (!Find.WorldPawns.Contains(pawn) || pawn.GetCaravan() != null) &&
               !pawn.Destroyed && !pawn.Discarded && CanLeave(pawn);
    }

    /// <summary>
    ///     Only the colony's own pawns are starting pawns: the page and the game start treat every one as a colonist, and
    ///     anything else fails there. Moving between the two halves is fine, a pawn already in that half is not offered.
    /// </summary>
    public static bool CanBecomeStartingPawn(Pawn pawn, bool selected)
    {
        if (Find.GameInitData == null || pawn.Dead || pawn.Destroyed) return false;
        if (Find.FactionManager == null || pawn.Faction != Faction.OfPlayer) return false;
        return IsSelected(pawn) != selected;
    }

    public static bool CanJoinCaravan(Pawn pawn)
    {
        return !pawn.Dead && !pawn.Destroyed && OtherCaravans(pawn).Any() && CanLeave(pawn);
    }

    public static void MakeWorldPawn(Pawn pawn)
    {
        TakeOut(pawn);
        PersistenceUtility.AddToWorldPawns(pawn);
    }

    /// <param name="selected">
    ///     The selected half takes the place of the last selected pawn, which drops to the left behind ones, as it does
    ///     when dragging a pawn over the line on the page; the other half is the end of the list.
    /// </param>
    public static void MakeStartingPawn(Pawn pawn, bool selected)
    {
        var init = Find.GameInitData;
        var list = init.startingAndOptionalPawns;
        // A pawn moving between the halves keeps its request; a new one gets the one the page would make.
        var from = list.IndexOf(pawn);
        var request = from < 0
            ? StartingPawnUtility.DefaultStartingPawnRequest
            : StartingPawnUtility.GetGenerationRequest(from);
        TakeOut(pawn);

        var to = selected ? Math.Clamp(SelectedCount(init) - 1, 0, list.Count) : list.Count;
        // The requests are only made as far as they have been asked for: fill up to here, so this one lands in place.
        if (to > 0) StartingPawnUtility.EnsureGenerationRequestInRangeOf(to - 1);
        list.Insert(to, pawn);
        StartingPawnUtility.StartingAndOptionalPawnGenerationRequests.Insert(to, request);

        if (!init.startingPossessions.ContainsKey(pawn)) StartingPawnUtility.GeneratePossessions(pawn);
    }

    public static void JoinCaravan(Pawn pawn, Caravan caravan)
    {
        // A caravan's pawns are world pawns too, and the caravan keeps its own list: take it out of the other places,
        // but leave the world pawns alone. AddPawn takes it off the map itself.
        TakeOut(pawn, true);
        caravan.AddPawn(pawn, true);
    }

    /// <summary>Takes the pawn off the list along with its request. Its possessions are kept, in case it comes back.</summary>
    private static void RemoveStartingPawn(Pawn pawn)
    {
        var list = Find.GameInitData?.startingAndOptionalPawns;
        var index = list?.IndexOf(pawn) ?? -1;
        if (index < 0) return;

        list!.RemoveAt(index);
        var requests = StartingPawnUtility.StartingAndOptionalPawnGenerationRequests;
        if (index < requests.Count) requests.RemoveAt(index);
    }

    /// <summary>Takes the pawn out of the map, caravan, world pawns or starting pawns it is in.</summary>
    public static void TakeOut(Pawn pawn, bool keepInWorldPawns = false)
    {
        if (pawn.Spawned) pawn.DeSpawn();
        pawn.GetCaravan()?.RemovePawn(pawn);
        pawn.holdingOwner?.Remove(pawn);
        RemoveStartingPawn(pawn);
        if (!keepInWorldPawns && Find.WorldPawns?.Contains(pawn) == true) Find.WorldPawns.RemovePawn(pawn);
    }
}
