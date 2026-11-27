using RimWorld;
using Verse;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>What the pickers say about how well something fits a pawn.</summary>
internal static class FitTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("fit", "traits: owned and other degrees refused, conflicts are a limit", Traits);
    }

    private static void Traits()
    {
        var pawn = SaveAndLoad(Colonist, "fit1", Dir);
        var traits = pawn.story.traits;
        foreach (var trait in traits.allTraits.ToList()) traits.RemoveTrait(trait);

        // A def with two degrees, and two defs that conflict.
        var spectrum = DefDatabase<TraitDef>.AllDefs.First(d => d.degreeDatas.Count > 1);
        var first = new TraitRecord(spectrum, spectrum.degreeDatas[0]);
        var second = new TraitRecord(spectrum, spectrum.degreeDatas[1]);

        Expect(new TraitFit(pawn).Compatible(first), "a trait the pawn lacks is not compatible");
        Expect(TraitFit.TryAdd(pawn, first), "the trait was not added");
        Expect(TraitFit.Has(pawn, first), "the pawn does not have the added trait");

        var fit = new TraitFit(pawn);
        Expect(!fit.Compatible(first), "an owned trait is compatible");
        Expect(!fit.Compatible(second), "another degree of an owned trait is compatible");
        Expect(!TraitFit.TryAdd(pawn, first), "an owned trait was added again");
        Expect(!TraitFit.TryAdd(pawn, second), "another degree of an owned trait was added");
        Expect(traits.allTraits.Count == 1, $"{traits.allTraits.Count} traits, expected 1");

        var one = DefDatabase<TraitDef>.AllDefs.First(d =>
            d != spectrum && DefDatabase<TraitDef>.AllDefs.Any(o => o != d && d.ConflictsWith(o)));
        var other = DefDatabase<TraitDef>.AllDefs.First(o => o != one && one.ConflictsWith(o));
        traits.RemoveTrait(traits.allTraits[0]);
        TraitFit.TryAdd(pawn, new TraitRecord(one, one.degreeDatas[0]));

        var clash = new TraitRecord(other, other.degreeDatas[0]);
        fit = new TraitFit(pawn);
        Expect(fit.Compatible(clash), "a conflicting trait is not compatible; it should only break a limit");
        Expect(!fit.WithinLimits(clash), "a conflicting trait is within limits");
    }
}
