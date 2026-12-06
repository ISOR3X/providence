using Verse;

namespace Providence.Tests;

/// <summary>The object explorer's groups.</summary>
internal static class ExplorerTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("explorer", "groups add up and each object has one place", ExplorerGroups);
    }

    /// <summary>A group's sub-groups hold all it counts, and an object is in exactly one of them.</summary>
    private static List<ExplorerGroup> Subgroups(ExplorerGroup group, string what)
    {
        var subs = group.Items().Cast<ExplorerGroup>().ToList();
        Expect(subs.Sum(s => s.Count()) == group.Count(), $"{what}: sub-groups hold {subs.Sum(s => s.Count())}, " +
                                                          $"the group says {group.Count()}");
        // A group of objects lists as many as it counts; a group of groups counts what is in them (checked a level down).
        foreach (var sub in subs.Where(s => s.Items().FirstOrDefault() is not ExplorerGroup))
            Expect(sub.Items().Count() == sub.Count(), $"{what}/{sub.Label}: count and items differ");
        return subs;
    }

    private static void ExplorerGroups()
    {
        var map = Find.CurrentMap;

        var worldPawns = ExplorerGroup.For(Find.World).First(g => g.Id == "WorldPawns");
        var bySituation = Subgroups(worldPawns, "world pawns");
        foreach (var pawn in Find.WorldPawns.AllPawnsAliveOrDead.Take(50))
            Expect(bySituation.Count(s => s.Holds(pawn)) == 1,
                $"{pawn.LabelShort} is in {bySituation.Count(s => s.Holds(pawn))} situations");

        var animals = ExplorerGroup.For(map).First(g => g.Id == "Animals");
        var byTame = Subgroups(animals, "animals");
        Expect(byTame.Select(g => g.Label).SequenceEqual(["Tamed", "Wild"]), "animal groups are not Tamed and Wild");
        foreach (var tamed in byTame[0].Items().Cast<Pawn>())
            Expect(tamed.Faction is { Hidden: false }, $"{tamed.LabelShort} is in Tamed without a faction");
        foreach (var wild in byTame[1].Items().Cast<Pawn>())
            Expect(wild.Faction is null or { Hidden: true }, $"{wild.LabelShort} is wild but has a faction");
        foreach (var animal in map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Animal).Take(50))
            Expect(byTame.Count(k => k.Holds(animal)) == 1,
                $"{animal.LabelShort} is in {byTame.Count(k => k.Holds(animal))} groups");

        var items = ExplorerGroup.For(map).First(g => g.Id == "Items");
        var byCategory = Subgroups(items, "items");
        Expect(byCategory.Count > 1, "items are in one category");
        foreach (var category in byCategory) Subgroups(category, $"items/{category.Label}");
        foreach (var item in map.listerThings.AllThings.Where(t => ThingIndex.KindOf(t.def) == ThingIndex.Kind.Items)
                     .Take(80))
            Expect(byCategory.Count(c => c.Holds(item)) == 1,
                $"{item.LabelShort} is in {byCategory.Count(c => c.Holds(item))} categories");
    }
}