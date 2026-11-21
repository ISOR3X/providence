using RimWorld;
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

    private static string PresetFolder => Path.Combine(GenFilePaths.SaveDataFolderPath, "Providence", "Presets");

    public static string[] GetPresetFiles()
    {
        return Directory.Exists(PresetFolder) ? Directory.GetFiles(PresetFolder, "*.xml") : [];
    }

    /// <returns>The file written, or null when saving failed (the error is logged).</returns>
    public static string? SavePawn(Pawn pawn, string name, string? folder = null)
    {
        folder ??= PresetFolder;
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, GenFile.SanitizedFileName(name) + ".xml");
        try
        {
            var identity = PawnIdentity.From(pawn);
            Scribe.saver.InitSaving(path, RootNode);
            Scribe_Deep.Look(ref pawn, "pawn");
            Scribe_Deep.Look(ref identity, "identity");
            Scribe.saver.FinalizeSaving();
            return path;
        }
        catch (Exception e)
        {
            Log.Error($"[Providence] Failed to save {pawn} to {path}: {e}");
            Scribe.ForceStop();
            return null;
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
            PresetSanitizer.Sanitize(Scribe.loader.curXmlParent);

            Pawn? pawn = null;
            PawnIdentity? identity = null;
            Scribe_Deep.Look(ref pawn, "pawn");
            Scribe_Deep.Look(ref identity, "identity");

            // Before PostLoadInit, so that vanilla's ideo fallback sees the right faction.
            pawn?.SetFactionDirect(identity == null ? Current.Game?.World?.factionManager?.OfPlayer : identity.Resolve());
            IsolatedLoader.FinalizeLoadingIsolated();

            if (pawn == null) return null;
            PawnFixup.FixupLoadedPawn(pawn);
            PawnFixup.ReassignIDs(pawn);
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
