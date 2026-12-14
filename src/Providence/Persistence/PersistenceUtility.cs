using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Providence;

/// <summary>
///     Saving a pawn to a preset file and loading it back, into any world. It is plain Scribe with no patches: the load
///     reads the file in isolation (<see cref="IsolatedLoader" />), so what points outside the file comes back empty,
///     and then repairs the pawn (<see cref="PawnFixup" />). Faction is the one thing that is put back, from the
///     <see cref="PawnIdentity" /> saved beside the pawn.
/// </summary>
public static class PersistenceUtility
{
    private const string RootNode = "pawnPreset";

    /// <summary>The layout of a preset file. Raise it when a change means older files have to be read differently.</summary>
    public const int FormatVersion = 1;

    public static string PresetFolder => Path.Combine(GenFilePaths.SaveDataFolderPath, "Providence", "Presets");

    public static string[] GetPresetFiles(string? folder = null)
    {
        folder ??= PresetFolder;
        return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.xml") : [];
    }

    /// <returns>The file written, or null when saving failed (the error is logged).</returns>
    public static string? SavePawn(Pawn pawn, string name, string? folder = null)
    {
        folder ??= PresetFolder;
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, GenFile.SanitizedFileName(name) + ".xml");
        // Written beside the preset and moved over it when done, so a failed save keeps the preset it replaces.
        var temp = path + ".tmp";
        try
        {
            var summary = PawnSummary.From(pawn);
            var identity = PawnIdentity.From(pawn);
            Scribe.saver.InitSaving(temp, RootNode);
            // The game's own header: its version and the active mods, as in a save file.
            ScribeMetaHeaderUtility.WriteMetaHeader();
            var formatVersion = FormatVersion;
            Scribe_Values.Look(ref formatVersion, "formatVersion");
            // The summary first, so a list of presets can stop reading after it.
            Scribe_Deep.Look(ref summary, "summary");
            Scribe_Deep.Look(ref identity, "identity");
            Scribe_Deep.Look(ref pawn, "pawn");
            Scribe.saver.FinalizeSaving();
            File.Move(temp, path, true);
            SavePortrait(pawn, path);
            return path;
        }
        catch (Exception e)
        {
            Log.Error($"[Providence] Failed to save {pawn} to {path}: {e}");
            Scribe.ForceStop();
            File.Delete(temp);
            return null;
        }
    }

    // A preset without a thumbnail is still a good preset, so a render that fails does not fail the save.
    private static void SavePortrait(Pawn pawn, string path)
    {
        try
        {
            PresetPortrait.Save(pawn, path);
        }
        catch (Exception e)
        {
            Log.Warning($"[Providence] Saved {path} without a thumbnail: {e.Message}");
        }
    }

    /// <summary>
    ///     Keeps a pawn in the world pawns, which the game would otherwise drop: <c>PassToWorld</c> moves a free pawn of the
    ///     colony (or with no faction) to a random other faction, since the game has no colonists outside the colony. For
    ///     an editor that is wrong, so the faction the pawn had is put back.
    /// </summary>
    public static void AddToWorldPawns(Pawn pawn)
    {
        var faction = pawn.Faction;
        Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
        if (pawn.Faction != faction) pawn.SetFactionDirect(faction);
    }

    // The game hands out a random id instead when asked while a file is being loaded, if its own ids are not loaded yet
    // (a new game, the scenario editor). The ids are asked for here, between InitLoading and the read, so look away.
    private static int NextThingId(UniqueIDsManager ids)
    {
        var mode = Scribe.mode;
        Scribe.mode = LoadSaveMode.Inactive;
        try
        {
            return ids.GetNextThingID();
        }
        finally
        {
            Scribe.mode = mode;
        }
    }

    /// <returns>The loaded pawn, not spawned and in no world's lists, or null when loading failed.</returns>
    public static Pawn? LoadPawn(string filePath)
    {
        // ProgramState must not be Playing during load: sub-component constructors (e.g.
        // Pawn_NeedsTracker) and PostLoadInits trigger LifeStageWorker_HumanlikeAdult.
        // Notify_LifeStageStarted, which accesses pawn.story before it is populated and
        // crashes. MapInitializing matches the state used by the game's own save loader.
        var prevState = Current.ProgramState;
        Current.ProgramState = ProgramState.MapInitializing;
        try
        {
            Scribe.loader.InitLoading(filePath);
            // Tells the game's compatibility converters which version wrote what they are about to read.
            ScribeMetaHeaderUtility.LoadGameDataHeader(ScribeMetaHeaderUtility.ScribeHeaderMode.None, false);
            PresetSanitizer.Sanitize(Scribe.loader.curXmlParent);
            // Without a game there is nothing live to be mistaken for.
            if (Current.Game?.uniqueIDsManager is { } ids)
                ThingIdRemap.Apply(Scribe.loader.curXmlParent, () => NextThingId(ids));
            using var isolation = IsolatedLoader.Begin();

            Pawn? pawn = null;
            PawnIdentity? identity = null;
            Scribe_Deep.Look(ref pawn, "pawn");
            Scribe_Deep.Look(ref identity, "identity");

            // Before PostLoadInit, so that vanilla's ideo fallback sees the right faction.
            pawn?.SetFactionDirect(
                identity == null ? Current.Game?.World?.factionManager?.OfPlayer : identity.Resolve());
            isolation.FinalizeLoading();

            if (pawn == null) return null;
            PawnFixup.FixupLoadedPawn(pawn);
            // Things have their new ids from the XML already; what is left (hediffs, genes...) is renumbered here.
            foreach (var r in isolation.Loaded.Where(r => r is not Thing)) PawnFixup.AssignNewID(r);
            return pawn;
        }
        catch (Exception e)
        {
            Log.Error($"[Providence] Failed to load a pawn from {filePath}: {e}");
            Scribe.ForceStop();
            return null;
        }
        finally
        {
            Current.ProgramState = prevState;
        }
    }
}