using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     Puts new items on a map: into the colony's storage that accepts them, highest priority first, and what does not
///     fit there on the ground: near the trade drop spot of a colony, else near the player's pawns.
/// </summary>
public static class ItemPlacement
{
    /// <summary>
    ///     Places <paramref name="amount" /> of <paramref name="example" /> on the map, in as many stacks as that takes.
    ///     The example is one of them, so it is not to be used afterwards.
    /// </summary>
    public static Result Add(Map map, Thing example, int amount)
    {
        int stored = 0, dropped = 0, lost = 0;
        Thing? storedAt = null, droppedAt = null;
        (IntVec3 Cell, string Near)? drop = null;

        foreach (var stack in Stacks(example, amount))
        {
            var count = stack.stackCount;
            if (TryStore(map, stack, ref storedAt))
            {
                stored += count;
                continue;
            }

            // Part of it may have gone onto a stack in storage.
            stored += count - stack.stackCount;
            count = stack.stackCount;

            drop ??= DropSpot(map);
            if (GenPlace.TryPlaceThing(stack, drop.Value.Cell, map, ThingPlaceMode.Near, out var placed))
            {
                dropped += count;
                droppedAt ??= placed;
            }
            else
            {
                dropped += count - stack.stackCount;
                lost += stack.stackCount;
                stack.Destroy();
            }
        }

        // Otherwise it is only recounted every few seconds, and not at all while paused.
        map.resourceCounter.UpdateResourceCounts();
        return new Result(stored, dropped, lost, storedAt, droppedAt, drop?.Near ?? "");
    }

    // True once all of it is in storage; otherwise what is left is still in the stack.
    private static bool TryStore(Map map, Thing stack, ref Thing? storedAt)
    {
        foreach (var group in map.haulDestinationManager.AllGroupsListInPriorityOrder)
        {
            // Storage of others (a shelf in a ruin) is not the colony's to fill.
            if (group.parent is Thing building && building.Faction != Faction.OfPlayer) continue;
            if (!group.parent.Accepts(stack)) continue;

            foreach (var cell in group.CellsList)
            {
                if (cell.Fogged(map) || !StoreUtility.IsGoodStoreCell(cell, map, stack, null, Faction.OfPlayer))
                    continue;

                var before = stack.stackCount;
                var all = GenPlace.TryPlaceThing(stack, cell, map, ThingPlaceMode.Direct);
                // Looked up in the cell: the stack itself is gone when it went onto one that was there.
                if (all || stack.stackCount < before)
                    storedAt ??= cell.GetThingList(map).FirstOrDefault(t => t.def == stack.def);
                if (all) return true;
            }
        }

        return false;
    }

    // Where to drop what is not stored, and how to say where that is. Without a colony the game's trade drop spot is
    // a random cell anywhere on the map, and under a roof it may find none at all.
    private static (IntVec3 Cell, string Near) DropSpot(Map map)
    {
        if (map.listerBuildings.allBuildingsColonist.Count > 0 &&
            DropCellFinder.TradeDropSpot(map) is { IsValid: true } trade)
            return (trade, "the trade spot");

        // A colonist if there is one, else any of the player's: an animal or a mech.
        var pawn = map.mapPawns.FreeColonistsSpawned.FirstOrDefault() ??
                   map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).FirstOrDefault();
        if (pawn != null) return (pawn.Position, pawn.LabelShortCap);

        // The open cell nearest the middle, roofed or not, and in sight if any is.
        var middle = map.AllCells.Where(c => c.Standable(map)).OrderBy(c => c.Fogged(map))
            .ThenBy(c => c.DistanceToSquared(map.Center)).FirstOrFallback(map.Center);
        return (middle, "the middle of the map");
    }

    private static IEnumerable<Thing> Stacks(Thing example, int amount)
    {
        if (example.def.stackLimit > 1)
        {
            // Splitting is how the game itself makes another stack of the same: quality, color and the like go along.
            example.stackCount = amount;
            while (example.stackCount > example.def.stackLimit) yield return example.SplitOff(example.def.stackLimit);
            yield return example;
        }
        else
        {
            for (var i = 1; i < amount; i++) yield return Copy(example);
            yield return example;
        }
    }

    // What the thing panel can edit of a thing that does not stack.
    private static Thing Copy(Thing example)
    {
        var copy = ThingMaker.MakeThing(example.def, example.Stuff);
        if (example.def.useHitPoints) copy.HitPoints = example.HitPoints;
        if (example.TryGetQuality(out var quality))
            copy.TryGetComp<CompQuality>().SetQuality(quality, ArtGenerationContext.Outsider);
        if (example.TryGetComp<CompColorable>() is { Active: true } color) copy.SetColor(color.Color);
        if (example.GetStyleDef() is { } style) copy.SetStyleDef(style);
        if (example is Apparel { WornByCorpse: true } && copy is Apparel apparel) apparel.WornByCorpse = true;
        return copy;
    }

    /// <summary>
    ///     How many items went where, with one of the stacks in storage and one of those dropped, and what those were
    ///     dropped near.
    /// </summary>
    public readonly record struct Result(
        int Stored,
        int Dropped,
        int Lost,
        Thing? StoredAt,
        Thing? DroppedAt,
        string DroppedNear);
}