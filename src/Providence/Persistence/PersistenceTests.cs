using System.Text;
using System.Xml;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Providence.Persistence;

/// <summary>
///     Unattended save/load scenarios (<c>-ProvidenceTests</c>, with <c>-NoWindow</c>), run in a loaded game:
///     <c>-ProvidenceTestsSave=Name</c> picks the save (default: the bench's). Results go to ProvidenceTests.txt in the
///     save data folder, and the game quits. Every test also fails on any error the game logs while it runs.
/// </summary>
internal static class PersistenceTests
{
    private static readonly StringBuilder Report = new();
    private static readonly List<string> Errors = [];
    private static string _save = "";
    private static bool _loadRequested;
    private static bool _done;
    private static int _waited;
    private static int _failures;
    private static float? _originalVolume;

    public static bool Requested => GenCommandLine.CommandLineArgPassed("ProvidenceTests");

    public static void Install()
    {
        _save = GenCommandLine.TryGetCommandLineArg("ProvidenceTestsSave", out var save) ? save : "New Arrivals2";
        var harmony = new Harmony("providence.persistence-tests");
        harmony.Patch(AccessTools.Method(typeof(Root), nameof(Root.OnGUI)),
            postfix: new HarmonyMethod(typeof(PersistenceTests), nameof(AfterOnGui)));
        Application.logMessageReceived += (message, _, type) =>
        {
            if (type is LogType.Error or LogType.Exception) Errors.Add(message);
        };
    }

    private static void AfterOnGui()
    {
        if (_done || Event.current is not { type: EventType.Layout }) return;
        if (_originalVolume == null)
        {
            // Always muted. Master volume only: Prefs saves nothing for this setter, and it is put back before the game quits.
            _originalVolume = Prefs.VolumeMaster;
            Prefs.VolumeMaster = 0f;
        }

        if (!_loadRequested)
        {
            if (Current.ProgramState != ProgramState.Entry || LongEventHandler.AnyEventNowOrWaiting) return;
            _loadRequested = true;
            GameDataSaveLoader.LoadGame(_save);
            return;
        }

        if (Current.ProgramState != ProgramState.Playing || LongEventHandler.AnyEventNowOrWaiting)
        {
            // The save did not load (the error is in the game log): do not hang forever.
            if (++_waited > 20000) Abort($"save {_save} never finished loading");
            return;
        }

        _done = true;
        try
        {
            RunAll();
        }
        catch (Exception e)
        {
            Fail("harness", e.ToString());
        }

        Finish();
    }

    private static void RunAll()
    {
        var colonist = Find.CurrentMap.mapPawns.FreeColonists.First();
        var dir = Path.Combine(GenFilePaths.SaveDataFolderPath, "Providence", "Tests");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);

        Test("round trip", () => RoundTrip(colonist, dir));
        Test("fresh ids", () => FreshIds(colonist, dir));
        Test("other faction wins over the saved load id", () => OtherFaction(colonist, dir));
        Test("unknown faction def falls back to the colony", () => UnknownFaction(colonist, dir));
        Test("no faction stays none", () => NoFaction(colonist, dir));
        Test("previous ideos and precept thoughts are dropped", () => IdeoLeftovers(colonist, dir));
        Test("loading renumbers nothing outside the file", () => LeavesWorldAlone(colonist, dir));
        Test("portraits and pawn ids stay distinct after a load", () => CachesSurvive(colonist, dir));
        Test("a pawn moves between map, world pawns and caravan", () => Placement(colonist, dir));
        Test("starting pawns: halves, colony pawns only, page never left short", () => StartingPawns(colonist, dir));
        Test("explorer groups add up and each object has one place", ExplorerGroups);
        Test("corrupt file fails cleanly", () => Corrupt(dir));
        Test("library lists summary and thumbnail, delete removes both", () => Library(colonist, dir));
    }

    // ---- Scenarios ---------------------------------------------------------------------------------------------

    private static void RoundTrip(Pawn colonist, string dir)
    {
        var loaded = SaveAndLoad(colonist, "roundtrip", dir);
        Expect(loaded.Name.ToStringFull == colonist.Name.ToStringFull, "name differs");
        Expect(loaded.Faction == Faction.OfPlayer, $"faction is {loaded.Faction}");
        Expect(loaded.skills.skills.Count == colonist.skills.skills.Count, "skills differ");
        Expect(colonist.apparel.WornApparelCount > 0, "the test pawn wears nothing, so apparel is not tested");
        Expect(loaded.apparel.WornApparelCount == colonist.apparel.WornApparelCount,
            $"apparel: {loaded.apparel.WornApparelCount} worn, expected {colonist.apparel.WornApparelCount}");
        Expect(loaded.health.hediffSet.hediffs.Count == colonist.health.hediffSet.hediffs.Count, "hediffs differ");
        Expect(loaded.relations.directRelations.All(r => r.otherPawn != null), "null relation left");
        if (ModsConfig.IdeologyActive && loaded.Faction.ideos != null)
            Expect(loaded.ideo.Ideo == loaded.Faction.ideos.PrimaryIdeo, $"ideo is {loaded.ideo.Ideo}");
        Expect(Current.ProgramState == ProgramState.Playing, "program state not restored");
        Expect(Scribe.mode == LoadSaveMode.Inactive, "scribe left running");
    }

    private static void FreshIds(Pawn colonist, string dir)
    {
        var loaded = SaveAndLoad(colonist, "ids", dir);
        Expect(loaded.thingIDNumber != colonist.thingIDNumber, "same thing id");
        var original = colonist.health.hediffSet.hediffs.Select(h => h.loadID).ToHashSet();
        Expect(loaded.health.hediffSet.hediffs.All(h => !original.Contains(h.loadID)), "hediff load id reused");
    }

    private static void OtherFaction(Pawn colonist, string dir)
    {
        var other = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && !f.Hidden);
        if (other == null) throw new InvalidOperationException("the save has no other faction");

        var original = colonist.Faction;
        string path;
        try
        {
            colonist.SetFactionDirect(other);
            path = PersistenceUtility.SavePawn(colonist, "other", dir) ?? throw new InvalidOperationException("save failed");
        }
        finally
        {
            colonist.SetFactionDirect(original);
        }

        // As if the pawn came from a world where the colony was this faction's id.
        var doc = new XmlDocument();
        doc.Load(path);
        doc.DocumentElement!["pawn"]!["faction"]!.InnerText = Faction.OfPlayer.GetUniqueLoadID();
        doc.Save(path);

        var loaded = PersistenceUtility.LoadPawn(path) ?? throw new InvalidOperationException("load failed");
        Expect(loaded.Faction == other, $"faction is {loaded.Faction}, expected {other}");
        if (ModsConfig.IdeologyActive && other.ideos != null)
            Expect(loaded.ideo.Ideo == other.ideos.PrimaryIdeo, $"ideo is {loaded.ideo.Ideo}");
    }

    private static void UnknownFaction(Pawn colonist, string dir)
    {
        var path = PersistenceUtility.SavePawn(colonist, "unknown", dir) ?? throw new InvalidOperationException("save failed");
        var doc = new XmlDocument();
        doc.Load(path);
        var node = doc.DocumentElement!["identity"]!;
        node["isPlayer"]!.InnerText = "False";
        node["factionDef"]!.InnerText = "NoSuchFactionDef";
        doc.Save(path);

        var loaded = PersistenceUtility.LoadPawn(path) ?? throw new InvalidOperationException("load failed");
        Expect(loaded.Faction == Faction.OfPlayer, $"faction is {loaded.Faction}");
    }

    private static void NoFaction(Pawn colonist, string dir)
    {
        var original = colonist.Faction;
        try
        {
            colonist.SetFactionDirect(null);
            var loaded = SaveAndLoad(colonist, "none", dir);
            Expect(loaded.Faction == null, $"faction is {loaded.Faction}");
        }
        finally
        {
            colonist.SetFactionDirect(original);
        }
    }

    private static void IdeoLeftovers(Pawn colonist, string dir)
    {
        if (!ModsConfig.IdeologyActive) return;
        var ideo = Find.IdeoManager.IdeosListForReading.First();
        var precept = ideo.PreceptsListForReading.First();
        colonist.ideo.PreviousIdeos.Add(ideo);
        var memoryDef = DefDatabase<ThoughtDef>.AllDefs.First(d => d.IsMemory && d.thoughtClass == typeof(Thought_Memory));
        var memory = (Thought_Memory)ThoughtMaker.MakeThought(memoryDef);
        memory.sourcePrecept = precept;
        colonist.needs.mood.thoughts.memories.Memories.Add(memory);
        try
        {
            var loaded = SaveAndLoad(colonist, "ideo", dir);
            Expect(loaded.ideo.PreviousIdeos.Count == 0, "previous ideos kept");
            Expect(loaded.needs.mood.thoughts.memories.Memories.All(m => m.sourcePrecept == null),
                "precept thought kept");
        }
        finally
        {
            colonist.ideo.PreviousIdeos.Remove(ideo);
            colonist.needs.mood.thoughts.memories.Memories.Remove(memory);
        }
    }

    private static void Library(Pawn colonist, string dir)
    {
        // The library reads the real preset folder, so this uses a name nobody would pick and removes it again.
        var path = PersistenceUtility.SavePawn(colonist, "__providence_test_library") ??
                   throw new InvalidOperationException("save failed");
        try
        {
            Expect(File.Exists(PresetPortrait.PathFor(path)), "no thumbnail written");
            var entry = PresetLibrary.List().FirstOrDefault(e => e.Path == path);
            if (entry == null) throw new InvalidOperationException("preset not listed");
            try
            {
                Expect(entry.Name == colonist.Name.ToStringFull, $"name is {entry.Name}");
                Expect(entry.Summary.Age == colonist.ageTracker.AgeBiologicalYears, "age differs");
                Expect(entry.Summary.Faction == colonist.Faction.Name, $"faction is {entry.Summary.Faction}");
                Expect(entry.Portrait != null, "thumbnail did not load");
            }
            finally
            {
                entry.Release();
            }

            PresetLibrary.Delete(entry);
            Expect(!File.Exists(path) && !File.Exists(PresetPortrait.PathFor(path)), "files left after delete");
        }
        finally
        {
            File.Delete(path);
            File.Delete(PresetPortrait.PathFor(path));
        }
    }

    /// <summary>
    ///     Every id the game already handed out, before and after a load. A load that renumbers a faction, an ideo or
    ///     another pawn (by following a reference out of the loaded pawn) breaks the game's own lookups.
    /// </summary>
    private static List<string> WorldIds()
    {
        var ids = new List<string>();
        ids.AddRange(PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.Select(p => $"pawn {p.LabelShort} {p.thingIDNumber}"));
        ids.AddRange(Find.FactionManager.AllFactionsListForReading.Select(f => $"faction {f.Name} {f.loadID}"));
        ids.AddRange(Find.IdeoManager.IdeosListForReading.Select(i => $"ideo {i.name} {i.id}"));
        ids.Add($"colonist {Find.CurrentMap.mapPawns.FreeColonists.First().thingIDNumber}");
        return ids;
    }

    private static void LeavesWorldAlone(Pawn colonist, string dir)
    {
        var before = WorldIds();
        var loaded = SaveAndLoad(colonist, "world", dir);
        var after = WorldIds();
        foreach (var id in before.Except(after)) Problems.Add($"changed: {id}");
        Expect(loaded.thingIDNumber != colonist.thingIDNumber, "loaded pawn kept the saved id");
    }

    /// <summary>
    ///     The game caches pawn portraits in dictionaries keyed by the pawn, which compares pawns by id. A loaded pawn
    ///     that shares an id with another pawn (even for a moment) can take over its entry.
    /// </summary>
    private static void CachesSurvive(Pawn colonist, string dir)
    {
        RenderTexture Portrait(Pawn p)
        {
            return PortraitsCache.Get(p, new Vector2(64f, 64f), Rot4.South);
        }

        var pawns = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.Where(p => p.RaceProps.Humanlike).Take(12).ToList();
        var before = pawns.Select(p => (p, rt: Portrait(p))).ToList();
        Expect(before.Select(b => b.rt).Distinct().Count() == before.Count, "portraits shared before the load");

        var savedPath = PersistenceUtility.SavePawn(colonist, "caches", dir) ?? throw new InvalidOperationException("save failed");
        foreach (var (p, rt) in before) Expect(Portrait(p) == rt, $"after save: {p.LabelShort} portrait changed");
        var loaded = PersistenceUtility.LoadPawn(savedPath) ?? throw new InvalidOperationException("load failed");
        foreach (var (p, rt) in before) Expect(Portrait(p) == rt, $"after load: {p.LabelShort} (colonist: {p == colonist}) portrait changed");
        PersistenceUtility.AddToWorldPawns(loaded);
        Expect(loaded.Faction == colonist.Faction, $"faction after passing to the world: {loaded.Faction}");
        Expect(loaded.apparel.WornApparelCount == colonist.apparel.WornApparelCount,
            $"apparel after passing to the world: {loaded.apparel.WornApparelCount}");
        var loadedRt = Portrait(loaded);
        PortraitsCache.PortraitsCacheUpdate();

        Expect(!before.Any(b => b.rt == loadedRt), "the loaded pawn got another pawn's portrait");
        foreach (var (p, rt) in before) Expect(Portrait(p) == rt, $"{p.LabelShort}'s portrait changed");

        var ids = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.Select(p => p.thingIDNumber).ToList();
        Expect(ids.Distinct().Count() == ids.Count, "two pawns share an id");
        Expect(Find.WorldPawns.AllPawnsAliveOrDead.Contains(loaded), "loaded pawn is not in the world pawns");
        Expect(Find.WorldPawns.AllPawnsAliveOrDead.Count(p => ReferenceEquals(p, loaded)) == 1, "loaded pawn listed twice");
    }

    private static void Placement(Pawn colonist, string dir)
    {
        var map = Find.CurrentMap;
        var pawn = SaveAndLoad(colonist, "place1", dir);
        var other = SaveAndLoad(colonist, "place2", dir);

        // Map -> world pawns: off the map, in the world pawns, still of the colony.
        GenSpawn.Spawn(pawn, map.Center, map);
        Expect(pawn.Spawned, "test pawn did not spawn");
        PawnPlacement.MakeWorldPawn(pawn);
        Expect(!pawn.Spawned && Find.WorldPawns.Contains(pawn), "not a world pawn after leaving the map");
        Expect(pawn.Faction == Faction.OfPlayer, $"faction changed to {pawn.Faction}");
        Expect(!PawnPlacement.CanBecomeWorldPawn(pawn), "offers world pawns to a world pawn");

        // World pawns -> caravan, with a caravan to join.
        PawnPlacement.MakeWorldPawn(other);
        var caravan = CaravanMaker.MakeCaravan([other], Faction.OfPlayer, map.Tile, true);
        Expect(PawnPlacement.CanJoinCaravan(pawn), "no caravan to join");
        PawnPlacement.JoinCaravan(pawn, caravan);
        Expect(caravan.ContainsPawn(pawn) && pawn.GetCaravan() == caravan, "not in the caravan");
        Expect(!PawnPlacement.CanJoinCaravan(pawn), "offers its own caravan");

        // Caravan -> world pawns: out of the caravan, still the colony's.
        PawnPlacement.MakeWorldPawn(pawn);
        Expect(pawn.GetCaravan() == null && !caravan.ContainsPawn(pawn), "still in the caravan");
        Expect(Find.WorldPawns.Contains(pawn), "not a world pawn after leaving the caravan");
        Expect(pawn.Faction == Faction.OfPlayer, $"faction changed to {pawn.Faction}");
        caravan.Destroy();
    }

    private static void StartingPawns(Pawn colonist, string dir)
    {
        // There is no Create character page in a running game, so make its data for the length of the test.
        var game = Current.Game;
        var before = game.InitData;
        game.InitData = new GameInitData { startingPawnCount = 2 };
        try
        {
            var list = game.InitData.startingAndOptionalPawns;
            var a = SaveAndLoad(colonist, "start1", dir);
            var b = SaveAndLoad(colonist, "start2", dir);
            var c = SaveAndLoad(colonist, "start3", dir);

            PawnPlacement.MakeStartingPawn(a, true);
            PawnPlacement.MakeStartingPawn(b, true);
            Expect(list.SequenceEqual([a, b]), "two selected pawns are not the first two");
            // A third takes the last selected place; the one it replaces drops to the left behind ones.
            PawnPlacement.MakeStartingPawn(c, true);
            Expect(list.SequenceEqual([a, c, b]), $"selected order: {string.Join(", ", list.Select(p => p.LabelShort))}");
            Expect(ExplorerGroup.SelectedStartingPawns(game).SequenceEqual([a, c]), "explorer selected half differs");
            Expect(ExplorerGroup.LeftBehindPawns(game).SequenceEqual([b]), "explorer left behind half differs");

            // Not offered the half it is in, offered the other.
            Expect(!PawnPlacement.CanBecomeStartingPawn(a, true) && PawnPlacement.CanBecomeStartingPawn(a, false),
                "halves offered wrongly");
            PawnPlacement.MakeStartingPawn(a, false);
            Expect(list[^1] == a && list.Count == 3, "not at the end of the left behind ones");

            // Only the colony's pawns.
            var stranger = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && !f.Hidden);
            var outsider = SaveAndLoad(colonist, "start4", dir);
            outsider.SetFactionDirect(stranger);
            Expect(!PawnPlacement.CanBecomeStartingPawn(outsider, true) &&
                   !PawnPlacement.CanBecomeStartingPawn(outsider, false), "a pawn of another faction is offered");

            // Pulling a selected pawn out would leave the list shorter than the page indexes it.
            Expect(PawnPlacement.CanLeave(list[0]), "cannot leave while there is a spare");
            PawnPlacement.TakeOut(list[2]);
            Expect(list.Count == 2 && !PawnPlacement.CanLeave(list[0]) && !PawnPlacement.CanBecomeWorldPawn(list[0]),
                "the list can be left short");
        }
        finally
        {
            game.InitData = before;
        }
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
            Expect(bySituation.Count(s => s.Holds(pawn)) == 1, $"{pawn.LabelShort} is in {bySituation.Count(s => s.Holds(pawn))} situations");

        var animals = ExplorerGroup.For(map).First(g => g.Id == "Animals");
        var byTame = Subgroups(animals, "animals");
        Expect(byTame.Select(g => g.Label).SequenceEqual(["Tamed", "Wild"]), "animal groups are not Tamed and Wild");
        foreach (var tamed in byTame[0].Items().Cast<Pawn>()) Expect(tamed.Faction is { Hidden: false }, $"{tamed.LabelShort} is in Tamed without a faction");
        foreach (var wild in byTame[1].Items().Cast<Pawn>()) Expect(wild.Faction is null or { Hidden: true }, $"{wild.LabelShort} is wild but has a faction");
        foreach (var animal in map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Animal).Take(50))
            Expect(byTame.Count(k => k.Holds(animal)) == 1, $"{animal.LabelShort} is in {byTame.Count(k => k.Holds(animal))} groups");

        var items = ExplorerGroup.For(map).First(g => g.Id == "Items");
        var byCategory = Subgroups(items, "items");
        Expect(byCategory.Count > 1, "items are in one category");
        foreach (var category in byCategory) Subgroups(category, $"items/{category.Label}");
        foreach (var item in map.listerThings.AllThings.Where(t => ThingIndex.KindOf(t.def) == ThingIndex.Kind.Items).Take(80))
            Expect(byCategory.Count(c => c.Holds(item)) == 1, $"{item.LabelShort} is in {byCategory.Count(c => c.Holds(item))} categories");
    }

    private static void Corrupt(string dir)
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "corrupt.xml");
        File.WriteAllText(path, "<pawnPreset><pawn Class=\"Verse.Pawn\"><kindDef>");
        var before = Errors.Count;
        var loaded = PersistenceUtility.LoadPawn(path);
        Expect(loaded == null, "returned a pawn");
        Expect(Scribe.mode == LoadSaveMode.Inactive, "scribe left running");
        Expect(Current.ProgramState == ProgramState.Playing, "program state not restored");
        // The failure is logged, which is what is wanted here.
        Errors.RemoveRange(before, Errors.Count - before);
    }

    // ---- Harness -----------------------------------------------------------------------------------------------

    private static Pawn SaveAndLoad(Pawn pawn, string name, string dir)
    {
        var path = PersistenceUtility.SavePawn(pawn, name, dir) ?? throw new InvalidOperationException("save failed");
        return PersistenceUtility.LoadPawn(path) ?? throw new InvalidOperationException("load failed");
    }

    private static readonly List<string> Problems = [];

    private static void Expect(bool ok, string problem)
    {
        if (!ok) Problems.Add(problem);
    }

    private static void Test(string name, Action body)
    {
        Problems.Clear();
        Errors.Clear();
        try
        {
            body();
        }
        catch (Exception e)
        {
            var frames = (e.StackTrace ?? "").Split('\n').Take(4).Select(l => l.Trim());
            Problems.Add($"threw {e.GetType().Name}: {e.Message} at {string.Join(" < ", frames)}");
        }

        foreach (var error in Errors) Problems.Add($"logged error: {error.Split('\n')[0]}");
        if (Problems.Count == 0) Report.AppendLine($"PASS  {name}");
        else Fail(name, string.Join("; ", Problems));
    }

    private static void Abort(string why)
    {
        _done = true;
        Fail("harness", why);
        Finish();
    }

    private static void Fail(string name, string why)
    {
        _failures++;
        Report.AppendLine($"FAIL  {name}: {why}");
    }

    private static void Finish()
    {
        Report.AppendLine(_failures == 0 ? "ALL PASSED" : $"{_failures} FAILED");
        if (_originalVolume is { } volume) Prefs.VolumeMaster = volume;
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "ProvidenceTests.txt"), Report.ToString());
        Root.Shutdown();
    }
}
