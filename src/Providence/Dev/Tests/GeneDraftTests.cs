using RimWorld;
using Verse;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>The gene picker's draft: what it says the genes will be, and how genes fit it.</summary>
internal static class GeneDraftTests
{
    private const int Rounds = 60;

    public static IEnumerable<TestCase> Cases()
    {
        if (!ModsConfig.BiotechActive) yield break;
        yield return new TestCase("genes", "the draft leaves the pawn alone and toggles both ways", Toggles);
        yield return new TestCase("genes", "a gene changes type and stays the same gene", Retypes);
        yield return new TestCase("genes", "the preview matches really applying the draft", PreviewMatches);
        yield return new TestCase("genes", "genes are judged against the draft, not themselves", Fits);
        yield return new TestCase("genes", "the issues are those of the genes the draft would leave", Issues);
    }

    private static Pawn Baseliner(string name)
    {
        var pawn = SaveAndLoad(Colonist, name, Dir);
        foreach (var gene in pawn.genes.GenesListForReading.ToList()) pawn.genes.RemoveGene(gene);
        return pawn;
    }

    // Two genes that override each other, with nothing else about them to get in the way.
    private static (GeneDef, GeneDef) ConflictingPair()
    {
        var plain = DefDatabase<GeneDef>.AllDefs
            .Where(d => !d.RandomChosen && d.prerequisite == null && d.biostatArc == 0 && d.minAgeActive <= 0f)
            .ToList();
        var first = plain.First(d => plain.Any(o => o != d && d.ConflictsWith(o)));
        return (first, plain.First(o => o != first && first.ConflictsWith(o)));
    }

    private static void Toggles()
    {
        var pawn = Baseliner("genes1");
        var (one, other) = ConflictingPair();
        pawn.genes.AddGene(one, false);
        pawn.genes.AddGene(one, true);
        var draft = new GeneDraft(pawn);

        Expect(!draft.HasChanges, "a new draft has changes");
        Expect(draft.Has(one), "an owned gene is not on");
        draft.Toggle(one);
        Expect(!draft.Has(one) && draft.Entries.Count(e => e.Change == GeneChange.Removed) == 2,
            "toggling did not remove both copies");
        draft.Toggle(one);
        Expect(draft.Has(one) && !draft.HasChanges, "toggling again did not keep both");

        draft.Toggle(other);
        Expect(draft.Has(other), "a staged gene is not on");
        Expect(draft.Entries.Count(e => e.Change == GeneChange.Added) == 1, "the addition is not one change");
        Expect(!pawn.genes.HasXenogene(other) && !pawn.genes.HasEndogene(other), "the draft changed the pawn");
        draft.Toggle(other);
        Expect(!draft.Has(other) && !draft.HasChanges, "the addition was not taken back");
    }

    private static void Retypes()
    {
        var pawn = Baseliner("genes5");
        var (one, other) = ConflictingPair();
        var gene = pawn.genes.AddGene(one, false);
        pawn.genes.AddGene(other, true);
        var draft = new GeneDraft(pawn);
        var type = draft.Type;

        draft.SetType(GeneType.Xenogene, draft.EntryFor(one));
        var entry = draft.EntryFor(one)!;
        Expect(entry is { Change: GeneChange.Edited, Xenogene: true }, "the gene is not shown as a changed xenogene");
        Expect(draft.Entries.Count(e => e.Change == GeneChange.Edited) == 1, "the new type is not one change");
        Expect(draft.Type == type, "changing an owned gene changed what additions get");
        Expect(pawn.genes.IsXenogene(gene) == false, "the draft changed the pawn");

        draft.SetType(GeneType.Endogene, entry);
        Expect(!draft.HasChanges, "changing the type back is still a change");

        draft.SetType(GeneType.Xenogene, draft.EntryFor(one));
        draft.Apply();
        Expect(pawn.genes.IsXenogene(gene) && pawn.genes.GenesListForReading.Count == 2,
            "the same gene did not move to the xenogenes");

        // Two copies of a def cannot end up with one type.
        pawn.genes.AddGene(one, false);
        draft = new GeneDraft(pawn);
        Expect(draft.Entries.Where(e => e.Def == one)
            .All(e => !draft.CanSetType(e, e.Xenogene ? GeneType.Endogene : GeneType.Xenogene)),
            "a copy can take the other copy's type");
    }

    private static void PreviewMatches()
    {
        var pawn = Baseliner("genes2");
        var pool = DefDatabase<GeneDef>.AllDefs.Where(d => !d.exclusionTags.NullOrEmpty()).ToList();
        var random = new Random(7);

        for (var round = 0; round < Rounds; round++)
        {
            var draft = new GeneDraft(pawn);
            foreach (var entry in draft.Entries.ToList())
                switch (random.Next(5))
                {
                    case 0:
                        draft.Toggle(entry.Def);
                        break;
                    case 1:
                        draft.SetType(entry.Xenogene ? GeneType.Endogene : GeneType.Xenogene,
                            draft.EntryFor(entry.Def));
                        break;
                }

            for (var i = random.Next(1, 5); i > 0; i--)
            {
                var def = pool[random.Next(pool.Count)];
                if (draft.EntryFor(def) != null) continue;
                draft.SetType(random.Next(2) == 0 ? GeneType.Endogene : GeneType.Xenogene);
                draft.Toggle(def);
            }

            var expected = draft.Entries.Where(e => e.Change != GeneChange.Removed).ToList();
            var totals = draft.Totals(true);
            // What the game picks at random can change what counts.
            var foretold = expected.All(e => !e.Undecided && !e.Def.RandomChosen && !ClearedByGame(e.Def));
            draft.Apply();
            Expect(!foretold || draft.Totals(false) == totals,
                $"round {round}: the totals are {draft.Totals(false)}, the preview had {totals}");

            var genes = pawn.genes.GenesListForReading;
            Expect(genes.Count == expected.Count,
                $"round {round}: {genes.Count} genes, the preview had {expected.Count}");
            foreach (var entry in expected)
            {
                var gene = genes.FirstOrDefault(g => g.def == entry.Def &&
                                                     pawn.genes.IsXenogene(g) == entry.Xenogene);
                if (gene == null)
                {
                    Expect(false, $"round {round}: {entry.Def.defName} is missing");
                    return;
                }

                // What the game picks at random cannot be foretold.
                if (entry.Undecided || entry.Def.RandomChosen) continue;
                if (gene.Active == entry.Active) continue;
                if (gene.Active && entry.OverriddenBy != null && ClearedByGame(entry.Def)) continue;
                Expect(false, $"round {round}: {entry.Def.defName} active is {gene.Active}, the preview said " +
                              $"{entry.Active} (really overridden by " +
                              $"{gene.overriddenByGene?.def.defName ?? "nothing"}, in the preview by " +
                              $"{entry.OverriddenBy?.defName ?? "nothing"})");
                return;
            }
        }
    }

    // When such a gene changes, Pawn_GeneTracker.Notify_GenesChanged clears who overrides every gene of its kind, so
    // one that conflicts with another gene can work until the genes change again. The preview shows it overridden.
    private static bool ClearedByGame(GeneDef def)
    {
        return def.fur != null || !def.forcedHeadTypes.NullOrEmpty() || def.bodyType.HasValue ||
               def.skinColorBase.HasValue || def.skinColorOverride.HasValue || def.hairColorOverride.HasValue ||
               def.skinIsHairColor;
    }

    private static void Issues()
    {
        var pawn = Baseliner("genes6");
        var (one, other) = ConflictingPair();
        var dependent = DefDatabase<GeneDef>.AllDefs.First(d => d.prerequisite != null && d.biostatArc == 0);
        var costly = DefDatabase<GeneDef>.AllDefs.Where(d => d.biostatMet < 0 && d.prerequisite == null)
            .OrderBy(d => d.biostatMet).Take(8).ToList();
        var draft = new GeneDraft(pawn);
        Expect(draft.Issues.Count == 0, "a baseliner has issues");

        draft.Toggle(dependent);
        Expect(draft.Issues.Any(i => i.Row == dependent && !i.Limit), "a missing prerequisite is no issue");
        draft.Toggle(dependent.prerequisite);
        Expect(draft.Issues.All(i => i.Row != dependent), "the prerequisite did not clear the issue");
        draft.Toggle(dependent.prerequisite);
        draft.Toggle(dependent);
        Expect(draft.Issues.Count == 0, "taking the additions back left issues");

        pawn.genes.AddGene(one, false);
        draft = new GeneDraft(pawn);
        draft.Toggle(other);
        Expect(draft.Issues.Count(i => i.Row == one || i.Row == other) == 1, "a new override is not one issue");
        draft.Apply();
        Expect(draft.Issues.All(i => i.Row != one && i.Row != other), "an override the pawn has is still an issue");

        var archite = DefDatabase<GeneDef>.AllDefs.First(d => d.biostatArc > 0 && d.prerequisite == null);
        draft.Toggle(archite);
        Expect(draft.Issues.Any(i => i.Row == archite && i.Limit), "an added archite gene is no issue");
        draft.Toggle(archite);

        foreach (var def in costly) draft.Toggle(def);
        Expect(draft.Issues.Count > 0 && draft.Issues[0] is { Limit: true, Row: null },
            "low metabolism is not the first issue");
    }

    private static void Fits()
    {
        var pawn = Baseliner("genes3");
        var (one, other) = ConflictingPair();
        pawn.genes.AddGene(one, true);
        var draft = new GeneDraft(pawn);
        var fit = new GeneFit(pawn, draft);

        Expect(fit.Compatible(one), "an owned gene conflicts with itself");
        Expect(!fit.Compatible(other), "a gene conflicting with an owned one is compatible");
        draft.Toggle(one);
        Expect(fit.Compatible(other), "removing the owned gene did not clear the conflict");
        draft.Toggle(other);
        Expect(fit.Compatible(other), "a staged gene conflicts with itself");
    }
}
