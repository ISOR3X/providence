using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     How well a gene fits a pawn with the genes a <see cref="GeneDraft" /> would leave it. The two questions are
///     those of the game's own xenotype editor: <i>compatible</i> is about this pawn, <i>within limits</i> is the
///     game's "restrictions": no archites, and the metabolism stays at or above what the game allows. A gene is judged
///     against the <i>other</i> genes, so one that is owned or staged does not count against itself.
/// </summary>
public sealed class GeneFit : PickerFit<GeneDef>
{
    private readonly GeneDraft _draft;
    private readonly Pawn _pawn;

    public GeneFit(Pawn pawn, GeneDraft draft)
    {
        _pawn = pawn;
        _draft = draft;
        // One change can change the answer for many other genes.
        draft.Changed += Invalidate;
    }

    protected override void Check(GeneDef def, Result result)
    {
        var others = _draft.Entries.Where(e => e.Change != GeneChange.Removed && e.Def != def).ToList();

        if (def.prerequisite != null && !others.Any(e => e.Def == def.prerequisite && e.Active))
            result.Problem($"Needs {def.prerequisite.LabelCap}, which the pawn does not have.", "Prerequisite");

        // The game lets one of two conflicting genes through and overrides the other; say which would clash. A gene
        // this one overrides still clashes with it.
        var conflicts = others
            .Where(e => (e.Active || e.Undecided || e.OverriddenBy == def) && e.Def.ConflictsWith(def))
            .Select(e => e.Def.LabelCap.ToString()).Distinct().ToList();
        if (conflicts.Count > 0)
            result.Problem($"Conflicts with {string.Join(", ", conflicts)}; one of them is overridden.", "Conflict");

        if (def.minAgeActive > 0f && _pawn.ageTracker.AgeBiologicalYears < def.minAgeActive)
            result.Problem($"Inactive until the pawn is {def.minAgeActive:0.#} years old.", "Too young");

        if (_pawn.mutant != null && _pawn.mutant.Def.disablesGenes.Contains(def))
            result.Problem($"Disabled by the pawn's mutant type ({_pawn.mutant.Def.LabelCap}).", "Disabled");

        if (def.biostatArc > 0) result.Limit($"Needs {def.biostatArc} archite capsule(s).");

        // The sum of the genes that count, which the game works out the same way (overridden ones do not).
        var metabolism = others.Where(e => e.OverriddenBy == null).Sum(e => e.Def.biostatMet) + def.biostatMet;
        var min = GeneTuning.BiostatRange.TrueMin;
        if (metabolism < min)
            result.Limit($"Metabolism would be {metabolism}, below the game's minimum of {min}.");
    }
}
