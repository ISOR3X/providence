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
