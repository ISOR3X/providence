using Verse;

namespace Providence;

/// <summary>What the explorer's filter menu can hide, each standing for one or more kinds of group.</summary>
public enum ExplorerFilter
{
    /// <summary>Colonists, prisoners, slaves, other and unspawned pawns.</summary>
    Pawns,
    Animals,
    Mechanoids,
    Buildings,
    Items,
    Plants,
    Corpses,
    Filth,
    OtherThings,
    Factions,
    WorldPawns
}
