using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     How well a gene fits a pawn that already has genes. The two questions are those of the game's own xenotype
///     editor: <i>compatible</i> is about this pawn, <i>within limits</i> is the game's "restrictions": no archites,
///     and the metabolism stays at or above what the game allows.
/// </summary>
public sealed class GeneFit(Pawn pawn) : PickerFit<GeneDef>
{
    // Computed once: the sum of the genes that count, which the game works out the same way (overridden ones do not).
    private readonly int _metabolism =
        pawn.genes.GenesListForReading.Where(g => !g.Overridden).Sum(g => g.def.biostatMet);

    /// <summary>"Endogene" or "Xenogene" when the pawn has the gene in that list; null when it has not.</summary>
    public GeneType? Has(GeneDef def)
    {
        if (pawn.genes.HasEndogene(def)) return GeneType.Endogene;
        return pawn.genes.HasXenogene(def) ? GeneType.Xenogene : null;
    }

    protected override void Check(GeneDef def, Result result)
    {
        if (Has(def) is { } has)
            result.Problem($"The pawn already has this gene ({(has == GeneType.Endogene ? "endogene" : "xenogene")}).",
                "Has");

        if (def.prerequisite != null && !pawn.genes.HasActiveGene(def.prerequisite))
            result.Problem($"Needs {def.prerequisite.LabelCap}, which the pawn does not have.", "Prerequisite");

        // The game lets the later of two conflicting genes through and overrides the other; say which would clash.
        var conflicts = pawn.genes.GenesListForReading
            .Where(g => g.Active && g.def != def && g.def.ConflictsWith(def)).Select(g => g.def.LabelCap.ToString())
            .ToList();
        if (conflicts.Count > 0)
            result.Problem($"Conflicts with {string.Join(", ", conflicts)}; one of them is overridden.", "Conflict");

        if (def.minAgeActive > 0f && pawn.ageTracker.AgeBiologicalYears < def.minAgeActive)
            result.Problem($"Inactive until the pawn is {def.minAgeActive:0.#} years old.", "Too young");

        if (pawn.mutant != null && pawn.mutant.Def.disablesGenes.Contains(def))
            result.Problem($"Disabled by the pawn's mutant type ({pawn.mutant.Def.LabelCap}).", "Disabled");

        if (def.biostatArc > 0) result.Limit($"Needs {def.biostatArc} archite capsule(s).");
        var min = GeneTuning.BiostatRange.TrueMin;
        if (_metabolism + def.biostatMet < min)
            result.Limit($"Metabolism would be {_metabolism + def.biostatMet}, below the game's minimum of {min}.");
    }
}