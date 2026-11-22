using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     Which body parts a hediff can be put on. Vanilla has no field for it: an implant or an added part is installed
///     by recipes that name the parts they apply to, and a few defs name a default part. Both are collected once at
///     startup, as part defs (not records), so they hold for a pawn of any race.
///     <para>
///         What depends on the pawn (a part that is missing, one that cannot be hit) is decided when asked for.
///     </para>
/// </summary>
[StaticConstructorOnStartup]
public static class HediffParts
{
    // The part the game puts a hediff on when it attaches it itself, which the def does not say. Only a starting
    // point in the picker: the hediff can be put elsewhere.
    private static readonly Dictionary<HediffDef, Predicate<BodyPartRecord>> Defaults = CollectDefaults();

    private static Dictionary<HediffDef, Predicate<BodyPartRecord>> CollectDefaults()
    {
        var map = new Dictionary<HediffDef, Predicate<BodyPartRecord>>();
        // The brain as the game finds it (HediffSet.GetBrain): the part that is the source of consciousness.
        Predicate<BodyPartRecord> brain = p => p.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource);

        void Add(HediffDef? def, Predicate<BodyPartRecord>? part)
        {
            // A def with a default install part already has the game choosing for it.
            if (def != null && part != null && def.defaultInstallPart == null) map.TryAdd(def, part);
        }

        // Named in data: what an ability, a building, a persona weapon or a hediff's own comp gives goes on the brain
        // (the game does so in code, whatever the def says), and an apparel's names its part.
        foreach (var ability in DefDatabase<AbilityDef>.AllDefs)
            foreach (var comp in ability.comps?.OfType<CompProperties_AbilityGiveHediff>() ?? [])
                if (comp.onlyBrain)
                    Add(comp.hediffDef, brain);

        foreach (var trait in DefDatabase<WeaponTraitDef>.AllDefs)
            foreach (var def in (trait.bondedHediffs ?? []).Concat(trait.equippedHediffs ?? []))
                Add(def, brain);

        foreach (var thing in DefDatabase<ThingDef>.AllDefs)
        {
            foreach (var comp in thing.comps?.OfType<CompProperties_CauseHediff_AoE>() ?? [])
                Add(comp.hediff, brain);
            foreach (var comp in thing.comps?.OfType<CompProperties_CauseHediff_Apparel>() ?? [])
                Add(comp.hediff, comp.part == null ? null : p => p.def == comp.part);
        }

        foreach (var def in DefDatabase<HediffDef>.AllDefs)
            foreach (var comp in def.comps?.OfType<HediffCompProperties_GiveHediffsInRange>() ?? [])
                Add(comp.hediff, brain);

        // Only in code. Named, as the defs of a mod that is not loaded are not there.
        foreach (var name in new[] { "PsychicAmplifier", "PsychicLove", "PregnancyMood", "NeuralSupercharge", "BandNode" })
            Add(DefDatabase<HediffDef>.GetNamedSilentFail(name), brain);
        Add(DefDatabase<HediffDef>.GetNamedSilentFail("PorcupineQuill"), p => p.parent == null);

        return map;
    }

    private static readonly Dictionary<HediffDef, HashSet<BodyPartDef>> Fixed = Collect();

    private static Dictionary<HediffDef, HashSet<BodyPartDef>> Collect()
    {
        var map = new Dictionary<HediffDef, HashSet<BodyPartDef>>();

        void Add(HediffDef def, BodyPartDef part)
        {
            if (!map.TryGetValue(def, out var set)) map[def] = set = [];
            set.Add(part);
        }

        foreach (var recipe in DefDatabase<RecipeDef>.AllDefs)
        {
            if (recipe.addsHediff == null || recipe.appliedOnFixedBodyParts.NullOrEmpty()) continue;
            foreach (var part in recipe.appliedOnFixedBodyParts) Add(recipe.addsHediff, part);
        }

        foreach (var def in DefDatabase<HediffDef>.AllDefs)
            if (def.defaultInstallPart != null)
                Add(def, def.defaultInstallPart);

        return map;
    }

    /// <summary>Whether the hediff needs a part: an implant or a missing part is nothing without one.</summary>
    private static bool NeedsPart(HediffDef def)
    {
        var c = def.hediffClass;
        return c != null && (typeof(Hediff_Implant).IsAssignableFrom(c) || typeof(Hediff_MissingPart).IsAssignableFrom(c));
    }

    /// <summary>
    ///     Whether it can go on no part, which is the whole body. Not when it needs one, and not when only some parts
    ///     take it unless the game picks one itself (a default part).
    /// </summary>
    public static bool AllowsWholeBody(HediffDef def)
    {
        if (NeedsPart(def)) return def.defaultInstallPart != null;
        return def.defaultInstallPart != null || !Fixed.ContainsKey(def);
    }

    /// <summary>
    ///     The parts of <paramref name="pawn" /> the hediff can be on: ones that are not missing (the game refuses
    ///     those) and, where it is known, the ones it can be installed on; an injury also needs a part that can be hit.
    /// </summary>
    public static IEnumerable<BodyPartRecord> For(Pawn pawn, HediffDef? def)
    {
        var parts = pawn.health.hediffSet.GetNotMissingParts();
        if (def == null) return parts;

        if (Fixed.TryGetValue(def, out var allowed)) parts = parts.Where(p => allowed.Contains(p.def));
        if (def.hediffClass != null && typeof(Hediff_Injury).IsAssignableFrom(def.hediffClass))
            parts = parts.Where(p => p.coverageAbs > 0f);
        return parts;
    }

    /// <summary>
    ///     Where the picker starts a hediff: the part the game attaches it to itself (the brain for a psylink), else
    ///     none where that is allowed, else the first part it fits.
    /// </summary>
    public static BodyPartRecord? Initial(Pawn pawn, HediffDef def)
    {
        var parts = For(pawn, def);
        if (Defaults.TryGetValue(def, out var wanted) && parts.FirstOrDefault(p => wanted(p)) is { } part)
            return part;
        return AllowsWholeBody(def) ? null : parts.FirstOrDefault();
    }

    /// <summary>
    ///     The hediff on the pawn that <paramref name="added" /> would be merged into when added, or null if it would
    ///     be a hediff of its own. The game merges the same def on the same part (severities add up, the age
    ///     resets), except where a class says otherwise. A part left for the game to choose is not known here.
    /// </summary>
    public static Hediff? WouldMergeInto(Pawn pawn, Hediff added)
    {
        var existing = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == added.def && h.Part == added.Part);
        return existing switch
        {
            null or Hediff_DarknessExposure => null,
            // As Hediff_Injury.TryMergeWith: neither tended nor permanent.
            Hediff_Injury injury => injury.def.injuryProps.canMerge && !injury.IsTended() && !injury.IsPermanent() &&
                                    !added.IsTended() && !added.IsPermanent()
                ? existing
                : null,
            Hediff_ChemicalDependency dependency => added is Hediff_ChemicalDependency other &&
                                                    other.chemical == dependency.chemical
                ? existing
                : null,
            _ => existing
        };
    }

    public static bool IsValid(Pawn pawn, HediffDef def, BodyPartRecord? part)
    {
        return part == null ? AllowsWholeBody(def) : For(pawn, def).Contains(part);
    }

    /// <summary>
    ///     What to show for no part: the game picks a random one of the default part's kind itself, otherwise it is the
    ///     whole body.
    /// </summary>
    public static string NoPartLabel(HediffDef? def)
    {
        return def?.defaultInstallPart != null ? $"Random {def.defaultInstallPart.label}" : "Whole body";
    }
}
