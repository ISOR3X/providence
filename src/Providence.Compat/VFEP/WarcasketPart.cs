using VFEPirates;
using Verse;

namespace Providence.Compat.VFEP;

/// <summary>One of the three slots of a warcasket: what it is called, and which defs are of it.</summary>
internal sealed class WarcasketPart(string label, Func<WarcasketDef, bool> isOf)
{
    public static readonly WarcasketPart[] All =
    [
        new("Armor frame", d => d.isArmor),
        new("Shoulder pads", d => d.isShoulderPads),
        new("Helmet", d => d.isHelmet)
    ];

    public string Label { get; } = label;

    public IEnumerable<WarcasketDef> Options()
    {
        return DefDatabase<WarcasketDef>.AllDefsListForReading.Where(isOf);
    }

    /// <summary>The piece of this slot the pawn wears, if any.</summary>
    public Apparel_Warcasket? Worn(Pawn pawn)
    {
        return pawn.apparel.WornApparel.OfType<Apparel_Warcasket>().FirstOrDefault(a => isOf((WarcasketDef)a.def));
    }
}
