using RimWorld;
using RimWorld.Planet;
using Verse;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>Moving a pawn between the map, the world pawns, a caravan and the starting pawns.</summary>
internal static class PlacementTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("placement", "a pawn moves between map, world pawns and caravan",
            () => Placement(Colonist, Dir));
        yield return new TestCase("placement", "starting pawns: halves, colony pawns only, page never left short",
            () => StartingPawns(Colonist, Dir));
        yield return new TestCase("placement",
            "starting pawns: possessions made, generation requests follow their pawns",
            () => StartingPawnBookkeeping(Colonist, Dir));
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
            Expect(list.SequenceEqual([a, c, b]),
                $"selected order: {string.Join(", ", list.Select(p => p.LabelShort))}");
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

    // What the Create character page and the game start keep beside the list: possessions by pawn, which both look up
    // without checking, and a generation request per place in the list, which "Randomize" uses.
    private static void StartingPawnBookkeeping(Pawn colonist, string dir)
    {
        var game = Current.Game;
        var before = game.InitData;
        var requests = StartingPawnUtility.StartingAndOptionalPawnGenerationRequests;
        var requestsBefore = requests.ToList();
        game.InitData = new GameInitData { startingPawnCount = 2 };
        requests.Clear();
        try
        {
            var init = game.InitData;
            var list = init.startingAndOptionalPawns;
            Pawn[] pawns = [.. Enumerable.Range(1, 4).Select(i => SaveAndLoad(colonist, $"book{i}", dir))];
            var (a, b, c, d) = (pawns[0], pawns[1], pawns[2], pawns[3]);

            foreach (var pawn in new[] { a, b, c })
            {
                PawnPlacement.MakeStartingPawn(pawn, false);
                Expect(init.startingPossessions.ContainsKey(pawn), $"no possessions entry for {pawn.LabelShort}");
            }

            // Tell the requests apart by marking each with its pawn.
            foreach (var pawn in list) Mark(pawn, pawn.ThingID);
            var possessions = init.startingPossessions[c];

            // Between the halves: the request moves with the pawn, and what it had stays what it had.
            PawnPlacement.MakeStartingPawn(c, true);
            ExpectRequestsFollow("after a move");
            Expect(ReferenceEquals(init.startingPossessions[c], possessions), "possessions replaced by a move");

            // A new pawn in the middle gets a request of its own, and pushes the others' along with them.
            PawnPlacement.MakeStartingPawn(d, true);
            Expect(Request(d).FixedLastName == null, "a new pawn took another's request");
            Mark(d, d.ThingID);
            ExpectRequestsFollow("after an insert");

            PawnPlacement.TakeOut(a);
            ExpectRequestsFollow("after a removal");

            PawnGenerationRequest Request(Pawn pawn)
            {
                return StartingPawnUtility.GetGenerationRequest(list.IndexOf(pawn));
            }

            void Mark(Pawn pawn, string mark)
            {
                var request = Request(pawn);
                request.FixedLastName = mark;
                StartingPawnUtility.SetGenerationRequest(list.IndexOf(pawn), request);
            }

            void ExpectRequestsFollow(string when)
            {
                foreach (var pawn in list)
                    Expect(Request(pawn).FixedLastName == pawn.ThingID, $"{pawn.LabelShort} lost its request {when}");
            }
        }
        finally
        {
            game.InitData = before;
            requests.Clear();
            requests.AddRange(requestsBefore);
        }
    }
}