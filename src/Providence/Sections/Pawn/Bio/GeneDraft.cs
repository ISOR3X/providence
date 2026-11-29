using RimWorld;
using Verse;

namespace Providence;

public enum GeneChange
{
    None,
    Added,
    Removed,

    /// <summary>A gene the pawn keeps that moves between the endogenes and the xenogenes.</summary>
    Edited
}

/// <summary>One gene as it would be after the draft is applied, or one that would be gone.</summary>
public sealed class GeneEntry
{
    internal GeneEntry(GeneDef def, bool xenogene, Gene? existing, GeneChange change)
    {
        Def = def;
        Xenogene = xenogene;
        Existing = existing;
        Change = change;
    }

    public GeneDef Def { get; }

    /// <summary>What the gene would be, which for an edited gene is not what it is now.</summary>
    public bool Xenogene { get; }

    /// <summary>The pawn's gene; null for a staged addition.</summary>
    public Gene? Existing { get; }

    public GeneChange Change { get; }

    /// <summary>The gene that would override this one.</summary>
    public GeneDef? OverriddenBy { get; internal set; }

    /// <summary>The game picks at random between this gene and others, so which one works is not known yet.</summary>
    public bool Undecided { get; internal set; }

    /// <summary>Whether the gene would work: there, not overridden, old enough and not disabled.</summary>
    public bool Active { get; internal set; }

    /// <summary>A gene the pawn keeps as it is that works now and would be overridden.</summary>
    public bool NewlyOverridden => Change == GeneChange.None && OverriddenBy != null && Existing is { Overridden: false };

    public string Key => Existing != null ? "g" + Existing.loadID : "add" + Def.defName;
}

/// <summary>
///     The genes to add to, remove from and change on a pawn, and what the pawn's genes would be then. The pawn is only changed
///     by <see cref="Apply" />: adding a gene for real has effects that removing it does not undo.
/// </summary>
public sealed class GeneDraft(Pawn pawn) : IPickerDraft<GeneDef>
{
    private readonly List<(GeneDef def, bool xenogene)> _added = [];
    private readonly HashSet<Gene> _removed = [];

    // Never also in _removed.
    private readonly HashSet<Gene> _retyped = [];
    private List<GeneEntry>? _entries;
    private List<PickerIssue<GeneDef>>? _issues;

    /// <summary>
    ///     What a staged addition is added as. A pawn whose xenotype is inheritable gets endogenes by default, as the
    ///     genes of such a xenotype are.
    /// </summary>
    public GeneType Type { get; private set; } =
        pawn.genes.Xenotype.inheritable && !pawn.genes.UniqueXenotype ? GeneType.Endogene : GeneType.Xenogene;

    public event Action? Changed;

    /// <summary>Endogenes, then xenogenes, then the staged additions.</summary>
    public IReadOnlyList<GeneEntry> Entries => _entries ??= Build();

    /// <summary>The metabolism total first, then gene by gene.</summary>
    public IReadOnlyList<PickerIssue<GeneDef>> Issues => _issues ??= FindIssues();

    public bool HasChanges => _added.Count > 0 || _removed.Count > 0 || _retyped.Count > 0;

    /// <summary>
    ///     What the pawn's genes add up to now, or would after <see cref="Apply" />. As in the game, an overridden gene
    ///     does not count.
    /// </summary>
    public (int Complexity, int Metabolism, int Archites) Totals(bool after)
    {
        var counted = after
            ? Entries.Where(e => e.Change != GeneChange.Removed && e.OverriddenBy == null).Select(e => e.Def).ToList()
            : pawn.genes.GenesListForReading.Where(g => !g.Overridden).Select(g => g.def).ToList();
        return (counted.Sum(d => d.biostatCpx), counted.Sum(d => d.biostatMet), counted.Sum(d => d.biostatArc));
    }

    /// <summary>
    ///     The entry that stands for a def: its staged addition, or else the copy the pawn has, a working one first.
    /// </summary>
    public GeneEntry? EntryFor(GeneDef def)
    {
        return Entries.Where(e => e.Def == def)
            .OrderByDescending(e => e.Change == GeneChange.Added)
            .ThenByDescending(e => e.Active)
            .FirstOrDefault();
    }

    public bool Has(GeneDef def)
    {
        return Entries.Any(e => e.Def == def && e.Change != GeneChange.Removed);
    }

    /// <summary>
    ///     Drops a staged addition; removes the pawn's copies, dropping their edits; brings back removed ones; or else
    ///     stages an addition.
    /// </summary>
    public void Toggle(GeneDef def)
    {
        if (_added.RemoveAll(a => a.def == def) == 0)
        {
            var owned = pawn.genes.GenesListForReading.Where(g => g.def == def).ToList();
            if (owned.Count == 0)
            {
                _added.Add((def, Type == GeneType.Xenogene));
            }
            else if (owned.All(_removed.Contains))
            {
                _removed.ExceptWith(owned);
            }
            else
            {
                _removed.UnionWith(owned);
                _retyped.ExceptWith(owned);
            }
        }

        NotifyChanged();
    }

    /// <summary>
    ///     Whether the entry can be of this type: it stays, and no other copy of its def that stays has the type.
    /// </summary>
    public bool CanSetType(GeneEntry entry, GeneType type)
    {
        var xenogene = type == GeneType.Xenogene;
        return entry.Change != GeneChange.Removed &&
               !Entries.Any(e => e.Key != entry.Key && e.Def == entry.Def && e.Xenogene == xenogene &&
                                 e.Change != GeneChange.Removed);
    }

    /// <summary>
    ///     Changes the type of a gene: of a staged addition, which later additions then get too, or of one the pawn
    ///     has. Without an entry, only sets what additions are added as.
    /// </summary>
    public void SetType(GeneType type, GeneEntry? entry = null)
    {
        if (entry != null && !CanSetType(entry, type)) return;

        var xenogene = type == GeneType.Xenogene;
        if (entry?.Existing is { } gene)
        {
            if (pawn.genes.IsXenogene(gene) == xenogene) _retyped.Remove(gene);
            else _retyped.Add(gene);
        }
        else
        {
            Type = type;
            var index = _added.FindIndex(a => a.def == entry?.Def);
            if (index >= 0) _added[index] = (_added[index].def, xenogene);
        }

        NotifyChanged();
    }

    /// <summary>
    ///     Removals first, so an addition is not overridden by a gene on its way out; then the changes of type, so an
    ///     addition does not stand in their way.
    /// </summary>
    public void Apply()
    {
        foreach (var gene in _removed.ToList())
            if (pawn.genes.GenesListForReading.Contains(gene))
                pawn.genes.RemoveGene(gene);

        // In the order of the entries, which is the order the preview puts them in.
        foreach (var entry in Entries.Where(e => e.Change == GeneChange.Edited).ToList())
            Move(entry.Existing!, entry.Xenogene);

        foreach (var (def, xenogene) in _added)
            if (pawn.genes.AddGene(def, xenogene) == null)
                Messages.Message($"{pawn.LabelShortCap} already has {def.LabelCap} as an endogene.",
                    MessageTypeDefOf.RejectInput, false);

        _added.Clear();
        _removed.Clear();
        _retyped.Clear();
        NotifyChanged();
    }

    // The game has no way to change a gene's type. Removing it and adding it anew would lose what it keeps (its
    // resource, cooldowns, the passion from before it), so the gene itself moves to the other list, and the game is
    // told its genes changed.
    private void Move(Gene gene, bool toXenogenes)
    {
        var genes = pawn.genes;
        var from = toXenogenes ? genes.endogenes : genes.xenogenes;
        if (!from.Remove(gene)) return;

        (toXenogenes ? genes.xenogenes : genes.endogenes).Add(gene);
        genes.cachedGenes = null;
        genes.CheckForOverrides();
        pawn.story?.traits?.RecalculateSuppression();
        genes.Notify_GenesChanged(gene.def);
    }

    private void NotifyChanged()
    {
        _entries = null;
        _issues = null;
        Changed?.Invoke();
    }

    private List<PickerIssue<GeneDef>> FindIssues()
    {
        var issues = new List<PickerIssue<GeneDef>>();
        var after = Entries.Where(e => e.Change != GeneChange.Removed).ToList();

        var metabolism = Totals(true).Metabolism;
        var min = GeneTuning.BiostatRange.TrueMin;
        if (metabolism < min)
        {
            var hunger = GeneTuning.MetabolismToFoodConsumptionFactorCurve.Evaluate(metabolism).ToStringPercent();
            issues.Add(new PickerIssue<GeneDef>(
                $"Metabolism: {metabolism} is below the minimum of {min} (hunger rate x{hunger}).", true, null));
        }

        foreach (var entry in after)
        {
            var def = entry.Def;
            if (def.prerequisite != null &&
                !after.Any(o => o.Def == def.prerequisite && (o.Active || o.Undecided)))
                Add($"Needs {def.prerequisite.LabelCap}.");

            // Only for what the draft adds: the pawn has paid for the rest, or never will.
            if (entry.Change == GeneChange.Added && def.biostatArc > 0)
                Add($"Would normally need {def.biostatArc} archite capsule(s).", true);

            // A gene that is overridden already is how the pawn is, not something the draft does.
            if (entry.OverriddenBy is { } by && entry.Existing is not { Overridden: true })
                Add($"Would be overridden by {by.LabelCap}.");

            if (pawn.ageTracker.AgeBiologicalYears < def.minAgeActive)
                Add($"Inactive until the pawn is {def.minAgeActive:0.#} years old.");

            if (pawn.mutant?.Def.disablesGenes.Contains(def) == true)
                Add($"Disabled by the pawn's mutant type ({pawn.mutant.Def.LabelCap}).");

            continue;

            void Add(string text, bool limit = false)
            {
                var issue = new PickerIssue<GeneDef>($"{def.LabelCap}: {text}", limit, def);
                // Two copies of a def can have the same wrong with them.
                if (!issues.Contains(issue)) issues.Add(issue);
            }
        }

        return issues;
    }

    private List<GeneEntry> Build()
    {
        var entries = new List<GeneEntry>();
        foreach (var gene in pawn.genes.Endogenes) entries.Add(Owned(gene, false));
        foreach (var gene in pawn.genes.Xenogenes) entries.Add(Owned(gene, true));
        entries.AddRange(_added.Select(a => new GeneEntry(a.def, a.xenogene, null, GeneChange.Added)));

        // In the order the game's own list would have them: xenogenes first, and in each list the genes that stay,
        // then those that move in, then the new ones.
        var after = entries.Where(e => e.Change != GeneChange.Removed)
            .OrderByDescending(e => e.Xenogene)
            .ThenBy(e => e.Change switch { GeneChange.Added => 2, GeneChange.Edited => 1, _ => 0 })
            .ToList();
        Override(after);
        if (HasChanges) OverrideRandomChosen(entries, after);

        foreach (var entry in after)
            entry.Active = entry.OverriddenBy == null && !entry.Undecided &&
                           pawn.ageTracker.AgeBiologicalYears >= entry.Def.minAgeActive &&
                           pawn.mutant?.Def.disablesGenes.Contains(entry.Def) != true;

        return entries;

        GeneEntry Owned(Gene gene, bool xenogene)
        {
            if (_removed.Contains(gene))
                return new GeneEntry(gene.def, xenogene, gene, GeneChange.Removed);
            return _retyped.Contains(gene)
                ? new GeneEntry(gene.def, !xenogene, gene, GeneChange.Edited)
                : new GeneEntry(gene.def, xenogene, gene, GeneChange.None);
        }
    }

    // Pawn_GeneTracker.CheckForOverrides, on the entries instead of the pawn's genes.
    private static void Override(List<GeneEntry> genes)
    {
        // A random chosen gene keeps who overrides it, for as long as that gene stays.
        foreach (var entry in genes)
            if (entry.Def.RandomChosen && entry.Existing?.overriddenByGene is { } by &&
                genes.Any(e => e.Existing == by))
                entry.OverriddenBy = by.def;

        for (var i = 0; i < genes.Count; i++)
        {
            var first = genes[i];
            if (first.Def.RandomChosen) continue;
            for (var j = i + 1; j < genes.Count; j++)
            {
                var second = genes[j];
                if (second.Def.RandomChosen || !first.Def.ConflictsWith(second.Def)) continue;
                if (first.Def.Overrides(second.Def, first.Xenogene, second.Xenogene))
                    second.OverriddenBy = first.Def;
                else
                    first.OverriddenBy = second.Def;
            }
        }
    }

    // Adding, removing or moving a random chosen gene makes the game choose again between the genes that conflict with it,
    // xenogenes before endogenes. Only a choice between one is known beforehand.
    private static void OverrideRandomChosen(List<GeneEntry> all, List<GeneEntry> after)
    {
        foreach (var changed in all.Where(e => e.Change != GeneChange.None && e.Def.RandomChosen))
        {
            var group = after.Where(e => e.Def.ConflictsWith(changed.Def)).ToList();
            if (group.Count == 0) continue;

            var candidates = group.Where(e => e.Xenogene).ToList();
            if (candidates.Count == 0) candidates = group;

            // The rest are overridden whichever it picks.
            foreach (var entry in group)
            {
                entry.Undecided = candidates.Count > 1 && candidates.Contains(entry);
                entry.OverriddenBy = entry.Undecided || entry == candidates[0] ? null : candidates[0].Def;
            }
        }
    }
}
