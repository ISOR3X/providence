using RimWorld;
using Verse;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>The cheat hediff: that what it is set to reaches the pawn, goes with it, and is gone with the hediff.</summary>
internal static class CheatTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("cheat", "tweaks change stats and capacities, and removal restores them", Effects);
        yield return new TestCase("cheat", "tweaks survive saving and loading the pawn", () => Persists(Colonist));
        yield return new TestCase("cheat", "a tweak that would kill is foreseen", Lethal);
    }

    /// <summary>A cheat for the pawn with one stat and one capacity tweaked, not added to it.</summary>
    internal static Hediff_Cheat Sample(Pawn pawn)
    {
        var cheat = (Hediff_Cheat)HediffMaker.MakeHediff(
            DefDatabase<HediffDef>.GetNamed("Providence_Cheat"), pawn);
        cheat.Stats.Add(new Hediff_Cheat.StatTweak(StatDefOf.MoveSpeed) { offset = 2f, factor = 1.5f });
        cheat.Capacities.Add(new Hediff_Cheat.CapacityTweak(PawnCapacityDefOf.Sight)
            { limited = true, max = 0.5f });
        return cheat;
    }

    private static void Effects()
    {
        var pawn = Colonist;
        // Asked for before, so that a cached value would show.
        var speed = pawn.GetStatValue(StatDefOf.MoveSpeed);
        var sight = pawn.health.capacities.GetLevel(PawnCapacityDefOf.Sight);
        var cheat = Sample(pawn);
        pawn.health.AddHediff(cheat);
        try
        {
            var faster = pawn.GetStatValue(StatDefOf.MoveSpeed);
            Expect(faster > speed * 1.5f, $"move speed went from {speed} to {faster}");
            Expect(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Sight) <= 0.5f, "sight is not limited");

            cheat.Stats[0].offset = 0f;
            cheat.Stats[0].factor = 2f;
            cheat.Changed();
            var doubled = pawn.GetStatValue(StatDefOf.MoveSpeed);
            Expect(Math.Abs(doubled - speed * 2f) < 0.3f, $"doubled move speed is {doubled}, was {speed}");

            var health = TabWorker.For(pawn).First(t => t.Id == "health");
            Expect(SectionTests.Build(pawn, health) > 0, "the health tab drew nothing");
        }
        finally
        {
            pawn.health.RemoveHediff(cheat);
        }

        Expect(Math.Abs(pawn.GetStatValue(StatDefOf.MoveSpeed) - speed) < 0.001f, "move speed was not restored");
        Expect(Math.Abs(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Sight) - sight) < 0.001f,
            "sight was not restored");
    }

    private static void Persists(Pawn pawn)
    {
        var cheat = Sample(pawn);
        pawn.health.AddHediff(cheat);
        try
        {
            var loaded = SaveAndLoad(pawn, "cheat", Dir).health.hediffSet.hediffs.OfType<Hediff_Cheat>().Single();
            var stat = loaded.Stats.Single();
            Expect(stat.stat == StatDefOf.MoveSpeed && stat.offset == 2f && stat.factor == 1.5f, "stat tweak differs");
            var capacity = loaded.Capacities.Single();
            Expect(capacity.capacity == PawnCapacityDefOf.Sight && capacity.limited && capacity.max == 0.5f &&
                   capacity.factor == 1f, "capacity tweak differs");
        }
        finally
        {
            pawn.health.RemoveHediff(cheat);
        }
    }

    private static void Lethal()
    {
        var pawn = Colonist;
        var cheat = Sample(pawn);
        pawn.health.AddHediff(cheat);
        try
        {
            var tweak = new Hediff_Cheat.CapacityTweak(PawnCapacityDefOf.Consciousness) { limited = true, max = 0f };
            var cause = DeathGuard.CauseIf(pawn, () =>
            {
                cheat.Capacities.Add(tweak);
                cheat.Rebuild();
            }, () =>
            {
                cheat.Capacities.Remove(tweak);
                cheat.Rebuild();
            });
            Expect(cause != null, "no consciousness was not foreseen to kill");
            Expect(!pawn.Dead && pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness) > 0f,
                "trying it out changed the pawn");
        }
        finally
        {
            pawn.health.RemoveHediff(cheat);
        }
    }
}
