using RimWorld;
using Verse;

namespace Providence;

/// <summary>A trait def holds several degrees, each of which is a trait of its own to pick.</summary>
public sealed record TraitRecord(TraitDef Def, TraitDegreeData Degree)
{
    public Trait ToTrait()
    {
        return new Trait(Def, Degree.degree);
    }
}

/// <summary>
///     How well a trait fits a pawn. <i>Compatible</i>: the game takes it and it works. <i>Within limits</i>: the rules
///     the game keeps to when it generates a pawn's traits (<see cref="PawnGenerator.GenerateTraitsFor" />).
/// </summary>
public sealed class TraitFit(Pawn pawn) : PickerFit<TraitRecord>
{
    /// <summary>The pawn has this very trait, suppressed or not.</summary>
    public static bool Has(Pawn pawn, TraitRecord record)
    {
        return pawn.story.traits.allTraits.Any(t => t.def == record.Def && t.Degree == record.Degree.degree);
    }

    /// <summary>
    ///     Gives the pawn the trait, unless it has it already (suppressed counts: a second copy is never wanted) or has
    ///     another degree of it, which the game refuses with no more than a line in the log.
    /// </summary>
    /// <returns>Whether the trait was added.</returns>
    public static bool TryAdd(Pawn pawn, TraitRecord record)
    {
        var traits = pawn.story.traits;
        if (Has(pawn, record) || traits.HasTrait(record.Def)) return false;

        traits.GainTrait(record.ToTrait());
        // Gaining a trait does not look at the pawn's genes; without this, one they suppress would work until the
        // genes next change.
        traits.RecalculateSuppression();
        pawn.Notify_DisabledWorkTypesChanged();
        pawn.skills?.Notify_SkillDisablesChanged();
        return true;
    }

    protected override void Check(TraitRecord record, Result result)
    {
        var def = record.Def;
        var traits = pawn.story.traits;

        if (Has(pawn, record))
            result.Problem("The pawn already has this trait.", "Has");
        else if (traits.GetTrait(def) is { } other)
            result.Problem($"The pawn has {other.LabelCap}, another degree of this trait; take that away first.",
                "Other degree");

        var gene = pawn.genes?.GenesListForReading.FirstOrDefault(g => g.Active && g.def.suppressedTraits != null &&
                                                                       g.def.suppressedTraits.Any(s =>
                                                                           s.def == def &&
                                                                           s.degree == record.Degree.degree));
        if (gene != null) result.Problem($"Suppressed by the gene {gene.LabelCap}, so it has no effect.", "Suppressed");

        var conflicts = traits.allTraits.Where(t => !t.Suppressed && t.def != def && def.ConflictsWith(t))
            .Select(t => t.LabelCap).ToList();
        if (conflicts.Count > 0) result.Limit($"Conflicts with {string.Join(", ", conflicts)}.");

        foreach (var backstory in new[] { pawn.story.Childhood, pawn.story.Adulthood })
            if (backstory != null && backstory.DisallowsTrait(def, record.Degree.degree))
                result.Limit($"Not allowed by the backstory {backstory.TitleCapFor(pawn.gender)}.");

        var tags = CharacterCardUtility.WorkTagsFrom(def.requiredWorkTags).Where(pawn.WorkTagIsDisabled)
            .Select(t => t.LabelTranslated().CapitalizeFirst()).ToList();
        var types = (def.requiredWorkTypes ?? []).Where(pawn.WorkTypeIsDisabled)
            .Select(t => t.labelShort.CapitalizeFirst());
        var work = tags.Concat(types).Distinct().ToList();
        if (work.Count > 0)
            result.Limit($"Needs work the pawn is incapable of: {string.Join(", ", work)}.");

        if (pawn.skills == null) return;

        foreach (var skill in def.forcedPassions ?? [])
            if (pawn.skills.GetSkill(skill).TotallyDisabled)
                result.Limit($"Gives a passion for {skill.LabelCap}, which is disabled for the pawn.");

        foreach (var skill in def.conflictingPassions ?? [])
            if (pawn.skills.GetSkill(skill).passion != Passion.None)
                result.Limit($"Conflicts with the pawn's passion for {skill.LabelCap}.");
    }
}