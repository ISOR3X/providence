using System.Runtime.CompilerServices;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Providence;

/// <summary>
///     A folder in the explorer: not an object itself, but a named, counted set of what lies under one ("Maps",
///     "Buildings", "Wall"). Its <see cref="Items" /> can be objects or further groups.
///     <para>
///         Groups are made anew every frame, so they are told apart by <see cref="Owner" /> (the object they are under)
///         and <see cref="Id" /> (their path below it), which is what the explorer remembers folds by.
///     </para>
/// </summary>
/// <param name="Count">
///     How many it holds, without listing them: the explorer asks it even while the group is closed, to leave empty
///     groups out.
/// </param>
/// <param name="Contains">
///     Whether something lies in this group or below it, for opening the way to a target. Defaults to looking through
///     <paramref name="Items" />, which is fine for short lists; big ones should answer it directly.
/// </param>
/// <param name="Icon">A def to take the row's icon from, for the groups that stand for one.</param>
/// <param name="Filter">The explorer filter that hides this group, if any; null for groups that always show.</param>
public sealed record ExplorerGroup(
    object Owner,
    string Id,
    string Label,
    Func<int> Count,
    Func<IEnumerable<object>> Items,
    Func<object, bool>? Contains = null,
    ThingDef? Icon = null,
    ExplorerFilter? Filter = null)
{
    public bool Holds(object o)
    {
        return Contains?.Invoke(o) ?? Items().Contains(o);
    }

    /// <summary>
    ///     What the explorer can show under <paramref name="o" />, empty groups included (the explorer leaves those out).
    ///     Their items are only listed when the group is open.
    /// </summary>
    public static IEnumerable<ExplorerGroup> For(object o)
    {
        switch (o)
        {
            case Game g:
                // While setting up a new game (Create character) the pawns belong to no map or world yet.
                // The Create character page splits one list at the scenario's number of starting pawns.
                yield return new ExplorerGroup(g, "StartingPawns", "Starting pawns",
                    () => SelectedStartingPawns(g).Count(), () => SelectedStartingPawns(g), Filter: ExplorerFilter.Pawns);
                yield return new ExplorerGroup(g, "LeftBehind", "Left behind",
                    () => LeftBehindPawns(g).Count(), () => LeftBehindPawns(g), Filter: ExplorerFilter.Pawns);
                yield return new ExplorerGroup(g, "Maps", "Maps", () => g.Maps.Count, () => g.Maps);
                if (g.World != null) yield return new ExplorerGroup(g, "World", "World", () => 1, () => [g.World]);
                break;
            case World w:
                yield return new ExplorerGroup(w, "Factions", "Factions", () => w.factionManager.AllFactions.Count(),
                    () => w.factionManager.AllFactions, Filter: ExplorerFilter.Factions);
                // By the game's own situations, since a long game has hundreds, most of them dead.
                yield return new ExplorerGroup(w, "WorldPawns", "World pawns",
                    () => w.worldPawns.AllPawnsAliveOrDead.Count,
                    () => WorldPawnIndex.For(w).Situations.Select(s => SituationGroup(w, s)),
                    o => o is Pawn p && w.worldPawns.Contains(p), Filter: ExplorerFilter.WorldPawns);
                break;
            case Map m:
                foreach (var group in MapPawnGroups(m)) yield return group;
                foreach (var group in MapThingGroups(m)) yield return group;
                break;
            case Pawn { RaceProps.Humanlike: true } p:
                yield return new ExplorerGroup(p, "Inventory", "Inventory", () => p.inventory?.innerContainer.Count ?? 0,
                    () => (IEnumerable<Thing>?)p.inventory?.innerContainer ?? []);
                yield return new ExplorerGroup(p, "Equipment", "Equipment",
                    () => p.equipment?.AllEquipmentListForReading.Count ?? 0,
                    () => p.equipment?.AllEquipmentListForReading ?? []);
                yield return new ExplorerGroup(p, "Apparel", "Apparel", () => p.apparel?.WornApparel.Count ?? 0,
                    () => p.apparel?.WornApparel ?? []);
                break;
        }
    }

    /// <summary>The first half of the list: the pawns that start on the map.</summary>
    public static IEnumerable<Pawn> SelectedStartingPawns(Game g)
    {
        return g.InitData == null ? [] : StartingPawns(g).Take(PawnPlacement.SelectedCount(g.InitData));
    }

    /// <summary>The rest of the list: the optional pawns, which become world pawns when the game starts.</summary>
    public static IEnumerable<Pawn> LeftBehindPawns(Game g)
    {
        return g.InitData == null ? [] : StartingPawns(g).Skip(PawnPlacement.SelectedCount(g.InitData));
    }

    /// <summary>Both halves: the pawns being set up on the Create character page; empty once the game has started.</summary>
    public static IEnumerable<Pawn> StartingPawns(Game g)
    {
        return g.InitData?.startingAndOptionalPawns ?? Enumerable.Empty<Pawn>();
    }

    // Map pawns, by how they relate to the colony. Each spawned pawn lands in exactly one of these.

    private static IEnumerable<ExplorerGroup> MapPawnGroups(Map m)
    {
        var mp = m.mapPawns;
        const ExplorerFilter people = ExplorerFilter.Pawns;
        yield return Pawns(m, "Colonists", people, () => mp.FreeColonistsSpawned);
        yield return Pawns(m, "Prisoners", people, () => mp.PrisonersOfColonySpawned);
        if (ModsConfig.IdeologyActive) yield return Pawns(m, "Slaves", people, () => mp.SlavesOfColonySpawned);
        // Tamed or not, since a map can hold hundreds of wild animals, which are mostly reached by other means anyway.
        yield return new ExplorerGroup(m, "Animals", "Animals", () => mp.AllPawnsSpawned.Count(p => p.RaceProps.Animal),
            () => [AnimalGroup(m, "Tamed", false), AnimalGroup(m, "Wild", true)],
            o => o is Pawn { Spawned: true } p && p.Map == m && p.RaceProps.Animal, Filter: ExplorerFilter.Animals);
        yield return Pawns(m, "Mechanoids", ExplorerFilter.Mechanoids,
            () => mp.AllPawnsSpawned.Where(p => p.RaceProps.IsMechanoid));
        // Whatever the groups above leave out: visitors, traders, raiders, entities, ghouls.
        yield return Pawns(m, "Other pawns", people, () => mp.AllPawnsSpawned.Where(p =>
            !p.RaceProps.Animal && !p.RaceProps.IsMechanoid && !mp.FreeColonistsSpawned.Contains(p) &&
            !mp.PrisonersOfColonySpawned.Contains(p) && !mp.SlavesOfColonySpawned.Contains(p)));
        // In caskets, pods, shuttles and the like: on the map, but not spawned.
        yield return Pawns(m, "Unspawned pawns", people, () => mp.AllPawnsUnspawned);
    }

    private static ExplorerGroup SituationGroup(World w, WorldPawnSituation situation)
    {
        var index = WorldPawnIndex.For(w);
        return new ExplorerGroup(w, $"WorldPawns/{situation}", WorldPawnIndex.Label(situation),
            () => index.Pawns(situation).Count, () => index.Pawns(situation),
            o => o is Pawn p && w.worldPawns.GetSituation(p) == situation);
    }

    /// <summary>
    ///     Wild: no faction, or one of the hidden ones (insects, say), which nobody keeps. Tamed: kept by a faction, the
    ///     colony's or another's.
    /// </summary>
    private static bool IsWild(Pawn animal)
    {
        return animal.Faction == null || animal.Faction.Hidden;
    }

    private static ExplorerGroup AnimalGroup(Map m, string label, bool wild)
    {
        IEnumerable<Pawn> Animals()
        {
            return m.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Animal && IsWild(p) == wild);
        }

        return new ExplorerGroup(m, $"Animals/{label}", label, () => Animals().Count(), Animals,
            o => o is Pawn { Spawned: true } p && p.Map == m && p.RaceProps.Animal && IsWild(p) == wild);
    }

    private static ExplorerGroup Pawns(Map m, string label, ExplorerFilter filter, Func<IEnumerable<Pawn>> pawns)
    {
        return new ExplorerGroup(m, label, label, () => pawns().Count(), pawns,
            o => o is Pawn p && pawns().Contains(p), Filter: filter);
    }

    // Map things. A group per kind of thing, and in it a group per def, so no list is ever thousands long. The defs
    // present are taken from a per-map index (see ThingIndex); the things themselves come straight from the game's
    // own per-def lists, which it keeps up to date.

    private static IEnumerable<ExplorerGroup> MapThingGroups(Map m)
    {
        var index = ThingIndex.For(m);
        foreach (var kind in ThingIndex.Kinds)
        {
            var id = kind.ToString();
            // Items have too many defs for one list (a hundred or more): a level of categories between.
            if (kind == ThingIndex.Kind.Items)
            {
                yield return new ExplorerGroup(m, id, ThingIndex.Label(kind),
                    () => index.DefsOf(kind).Sum(d => Things(m, d).Count),
                    () => index.ItemCategories().Select(c => CategoryGroup(m, id, c)),
                    o => o is Thing { Spawned: true } t && t.Map == m && ThingIndex.KindOf(t.def) == kind,
                    Filter: ThingIndex.FilterOf(kind));
                continue;
            }

            yield return new ExplorerGroup(m, id, ThingIndex.Label(kind),
                () => index.DefsOf(kind).Sum(d => Things(m, d).Count),
                () => index.DefsOf(kind).Select(d => DefGroup(m, id, d)),
                o => o is Thing { Spawned: true } t && t.Map == m && ThingIndex.KindOf(t.def) == kind,
                Filter: ThingIndex.FilterOf(kind));
        }
    }

    private static ExplorerGroup CategoryGroup(Map m, string parentId, ThingIndex.ItemCategory category)
    {
        var id = $"{parentId}/{category.Key}";
        return new ExplorerGroup(m, id, category.Label,
            () => category.Defs.Sum(d => Things(m, d).Count), () => category.Defs.Select(d => DefGroup(m, id, d)),
            o => o is Thing { Spawned: true } t && t.Map == m && category.Defs.Contains(t.def));
    }

    private static object DefGroup(Map m, string parentId, ThingDef def)
    {
        return new ExplorerGroup(m, $"{parentId}/{def.defName}", CrumbInfo.Label(def),
            () => Things(m, def).Count, () => Things(m, def),
            o => o is Thing { Spawned: true } t && t.Map == m && t.def == def, def);
    }

    /// <summary>
    ///     The map's things of <paramref name="def" />. Not <see cref="ListerThings.ThingsOfDef" />: that logs an error for
    ///     <c>MinifiedThing</c> (it wants a group request), though the per-def list it would read is the same one.
    /// </summary>
    private static List<Thing> Things(Map m, ThingDef def)
    {
        return m.listerThings.ThingsMatching(ThingRequest.ForDef(def));
    }
}
