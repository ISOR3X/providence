using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Providence;

/// <summary>
///     Which faction a saved pawn belonged to, written next to the pawn in a preset. Vanilla saves a pawn's faction as
///     its load ID (<c>Faction_3</c>), which only means something in the world the pawn was saved from: in another world
///     it matches nothing, or worse, a different faction. This stores what identifies a faction across worlds instead.
///     <para>
///         The ideology is deliberately not stored: with the faction resolved first, vanilla's own fallback in
///         <see cref="Pawn_IdeoTracker" /> gives the pawn the faction's primary ideo when it loads.
///     </para>
/// </summary>
public sealed class PawnIdentity : IExposable
{
    private string? _factionDef;
    private string? _factionName;
    private bool _isPlayer;

    /// <summary>False when the pawn had no faction (a wild animal, say), which stays that way on load.</summary>
    public bool HasFaction => _isPlayer || !_factionDef.NullOrEmpty();

    public void ExposeData()
    {
        Scribe_Values.Look(ref _factionDef, "factionDef");
        Scribe_Values.Look(ref _factionName, "factionName");
        Scribe_Values.Look(ref _isPlayer, "isPlayer");
    }

    public static PawnIdentity From(Pawn pawn)
    {
        var faction = pawn.Faction;
        return new PawnIdentity
        {
            _factionDef = faction?.def.defName,
            _factionName = faction?.Name,
            _isPlayer = faction is { IsPlayer: true }
        };
    }

    /// <summary>
    ///     The faction in the current world that best matches: the player faction when it was one, else the same def with
    ///     the same name, else any live faction of that def, else the player faction. Null when the pawn had no faction or
    ///     there is no world to resolve in (the main menu).
    /// </summary>
    public Faction? Resolve()
    {
        if (!HasFaction) return null;
        var manager = Current.Game?.World?.factionManager;
        if (manager == null) return null;
        if (_isPlayer) return manager.OfPlayer;

        var def = DefDatabase<FactionDef>.GetNamedSilentFail(_factionDef);
        if (def == null) return manager.OfPlayer;

        var candidates = manager.AllFactionsListForReading.Where(f => f.def == def).ToList();
        return candidates.FirstOrDefault(f => f.Name == _factionName)
               ?? candidates.FirstOrDefault(f => !f.defeated)
               ?? candidates.FirstOrDefault()
               ?? manager.OfPlayer;
    }
}
