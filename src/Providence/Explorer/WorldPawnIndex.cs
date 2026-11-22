using System.Runtime.CompilerServices;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Providence;

/// <summary>
///     The world pawns by situation (free, dead, in a caravan...), as the game classifies them. Working a pawn's situation
///     out takes several checks, and the explorer asks every frame, so it is rebuilt at most once a second: a pawn that
///     changes situation shows in its new group a little late, and the counts of these groups are as old as the index.
/// </summary>
internal sealed class WorldPawnIndex
{
    private const int RefreshFrames = 60;

    private static readonly ConditionalWeakTable<World, WorldPawnIndex> Indexes = new();

    private readonly Dictionary<WorldPawnSituation, List<Pawn>> _bySituation = [];
    private readonly World _world;
    private int? _builtFrame;

    private WorldPawnIndex(World world)
    {
        _world = world;
    }

    public static WorldPawnIndex For(World w)
    {
        return Indexes.GetValue(w, world => new WorldPawnIndex(world));
    }

    /// <summary>The situations that have pawns, in the game's order.</summary>
    public IEnumerable<WorldPawnSituation> Situations
    {
        get
        {
            Refresh();
            return _bySituation.Keys.OrderBy(s => s);
        }
    }

    public List<Pawn> Pawns(WorldPawnSituation situation)
    {
        Refresh();
        return _bySituation.TryGetValue(situation, out var pawns) ? pawns : [];
    }

    public static string Label(WorldPawnSituation situation)
    {
        return situation switch
        {
            WorldPawnSituation.Free => "Free",
            WorldPawnSituation.Dead => "Dead",
            WorldPawnSituation.FactionLeader => "Faction leaders",
            WorldPawnSituation.Kidnapped => "Kidnapped",
            WorldPawnSituation.Borrowed => "Borrowed",
            WorldPawnSituation.CaravanMember => "In caravans",
            WorldPawnSituation.InTravelingTransportPod => "In transport pods",
            WorldPawnSituation.ForSaleBySettlement => "For sale",
            WorldPawnSituation.ReservedByQuest => "Reserved by a quest",
            WorldPawnSituation.Teleporting => "Teleporting",
            WorldPawnSituation.StartingPawnLeftBehind => "Left behind at the start",
            _ => situation.ToString()
        };
    }

    private void Refresh()
    {
        if (_builtFrame is { } built && Time.frameCount - built < RefreshFrames) return;

        _builtFrame = Time.frameCount;
        foreach (var list in _bySituation.Values) list.Clear();
        foreach (var pawn in _world.worldPawns.AllPawnsAliveOrDead)
        {
            var situation = _world.worldPawns.GetSituation(pawn);
            if (situation == WorldPawnSituation.None) continue;
            if (!_bySituation.TryGetValue(situation, out var list)) _bySituation[situation] = list = [];
            list.Add(pawn);
        }

        foreach (var key in _bySituation.Where(e => e.Value.Count == 0).Select(e => e.Key).ToList())
            _bySituation.Remove(key);
    }
}
