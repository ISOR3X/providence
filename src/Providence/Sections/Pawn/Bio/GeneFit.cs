using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     How well a gene fits a pawn that already has genes, worked out once per gene and remembered: the pawn does not
///     change while a picker for it is open.
///     <para>
///         Two separate questions, as in the game's own xenotype editor. <i>Compatible</i> is about this pawn: the gene
///         would be added and would work. <i>Within limits</i> is the game's "restrictions": no archites, and the
///         metabolism stays at or above what the game allows. Neither stops an add; both only say what it costs.
///     </para>
/// </summary>
public sealed class GeneFit(Pawn pawn)
{
    private readonly Dictionary<GeneDef, Fit> _cache = [];

    // Computed once: the sum of the genes that count, which the game works out the same way (overridden ones do not).
    private readonly int _metabolism = pawn.genes.GenesListForReading.Where(g => !g.Overridden).Sum(g => g.def.biostatMet);

    /// <summary>The gene does not clash with the pawn, so adding it adds what it says.</summary>
    public bool Compatible(GeneDef def)
    {
        return Of(def).Problems.Count == 0;
    }

    /// <summary>The gene breaks none of the game's restrictions: no archites, and metabolism stays in range.</summary>
    public bool WithinLimits(GeneDef def)
    {
        return Of(def).Limits.Count == 0;
    }

    /// <summary>What is wrong with adding the gene, one line each; empty when it is compatible.</summary>
    public IReadOnlyList<string> Problems(GeneDef def)
    {
        return Of(def).Problems;
    }

    /// <summary>The restrictions the gene breaks, one line each; empty when it is within limits.</summary>
    public IReadOnlyList<string> Limits(GeneDef def)
    {
        return Of(def).Limits;
    }

    /// <summary>Short text for a table cell: the main problem, or nothing.</summary>
    public string Status(GeneDef def)
    {
        return Of(def).Status;
    }

    /// <summary>"Endogene" or "Xenogene" when the pawn has the gene in that list; null when it has not.</summary>
    public GeneType? Has(GeneDef def)
    {
        if (pawn.genes.HasEndogene(def)) return GeneType.Endogene;
        return pawn.genes.HasXenogene(def) ? GeneType.Xenogene : null;
    }

    private Fit Of(GeneDef def)
    {
        if (_cache.TryGetValue(def, out var fit)) return fit;
        return _cache[def] = Compute(def);
    }

    private Fit Compute(GeneDef def)
    {
        var problems = new List<string>();
        var status = "";

        void Add(string text, string shortText)
        {
            problems.Add(text);
            if (status.Length == 0) status = shortText;
        }

        if (Has(def) is { } has)
            Add($"The pawn already has this gene ({(has == GeneType.Endogene ? "endogene" : "xenogene")}).", "Has");

        if (def.prerequisite != null && !pawn.genes.HasActiveGene(def.prerequisite))
            Add($"Needs {def.prerequisite.LabelCap}, which the pawn does not have.", "Prerequisite");

        // The game lets the later of two conflicting genes through and overrides the other; say which would clash.
        var conflicts = pawn.genes.GenesListForReading
            .Where(g => g.Active && g.def != def && g.def.ConflictsWith(def)).Select(g => g.def.LabelCap.ToString())
            .ToList();
        if (conflicts.Count > 0)
            Add($"Conflicts with {string.Join(", ", conflicts)}; one of them is overridden.", "Conflict");

        if (def.minAgeActive > 0f && pawn.ageTracker.AgeBiologicalYears < def.minAgeActive)
            Add($"Inactive until the pawn is {def.minAgeActive:0.#} years old.", "Too young");

        if (pawn.mutant != null && pawn.mutant.Def.disablesGenes.Contains(def))
            Add($"Disabled by the pawn's mutant type ({pawn.mutant.Def.LabelCap}).", "Disabled");

        var limits = new List<string>();
        if (def.biostatArc > 0) limits.Add($"Needs {def.biostatArc} archite capsule(s).");
        var min = GeneTuning.BiostatRange.TrueMin;
        if (_metabolism + def.biostatMet < min)
            limits.Add($"Metabolism would be {_metabolism + def.biostatMet}, below the game's minimum of {min}.");

        return new Fit(problems, limits, status);
    }

    private sealed record Fit(IReadOnlyList<string> Problems, IReadOnlyList<string> Limits, string Status);
}
