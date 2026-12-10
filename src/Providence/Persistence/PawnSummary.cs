using Verse;

namespace Providence;

/// <summary>
///     What a preset list shows about a pawn without loading the pawn: written at the top of the preset file, so it can
///     be read on its own (see <see cref="PresetLibrary" />) and a list of presets costs one small read per file.
/// </summary>
public sealed class PawnSummary : IExposable
{
    public int Age;
    public string? Faction;
    public string? Kind;
    public string? Name;
    public string? Xenotype;

    public void ExposeData()
    {
        Scribe_Values.Look(ref Name, "name");
        Scribe_Values.Look(ref Age, "age");
        Scribe_Values.Look(ref Kind, "kind");
        Scribe_Values.Look(ref Xenotype, "xenotype");
        Scribe_Values.Look(ref Faction, "faction");
    }

    public static PawnSummary From(Pawn pawn)
    {
        return new PawnSummary
        {
            Name = pawn.Name?.ToStringFull ?? pawn.LabelShortCap,
            Age = pawn.ageTracker.AgeBiologicalYears,
            Kind = pawn.kindDef?.LabelCap,
            // Pawns have a gene tracker without Biotech too, but its label throws: there is no baseliner to name.
            Xenotype = ModsConfig.BiotechActive ? pawn.genes?.XenotypeLabelCap : null,
            Faction = pawn.Faction?.Name
        };
    }
}