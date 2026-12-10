using HarmonyLib;
using UnityEngine;
using Verse;

namespace Void.Dev;

/// <summary>
///     What every unattended run of the game needs, whether it is a benchmark or the tests: a hook into the game's GUI
///     loop to step a state machine from, muting the game, loading a save, and writing the result file before quitting.
///     Run the game with <c>-NoWindow</c>: <c>-Headless</c> fires no GUI events at all.
/// </summary>
public static class GameHarness
{
    private static readonly List<Action<EventType>> Steps = [];
    private static float? _originalVolume;

    public static bool Flag(string name)
    {
        return GenCommandLine.CommandLineArgPassed(name);
    }

    public static string Arg(string name, string fallback)
    {
        return GenCommandLine.TryGetCommandLineArg(name, out var value) ? value : fallback;
    }

    /// <summary>
    ///     Calls <paramref name="step" /> on every Layout and Repaint event of the game's GUI, as a postfix of
    ///     <c>Root.OnGUI</c>. Those are the events a real frame has; the step looks at <c>Event.current</c> to tell them
    ///     apart.
    /// </summary>
    public static void EveryGuiEvent(Action<EventType> step)
    {
        if (Steps.Count == 0)
            new Harmony("void.harness").Patch(AccessTools.Method(typeof(Root), nameof(Root.OnGUI)),
                postfix: new HarmonyMethod(typeof(GameHarness), nameof(AfterOnGui)));
        Steps.Add(step);
    }

    private static void AfterOnGui()
    {
        var type = Event.current?.type;
        if (type is not (EventType.Layout or EventType.Repaint)) return;
        foreach (var step in Steps.ToList()) step(type.Value);
    }

    /// <summary>
    ///     Master volume only: <c>Prefs</c> saves nothing for this setter, and <see cref="Quit" /> puts it back. Call it
    ///     as early as possible, before a save loads and starts making noise.
    /// </summary>
    public static void Mute()
    {
        if (_originalVolume != null) return;
        _originalVolume = Prefs.VolumeMaster;
        Prefs.VolumeMaster = 0f;
    }

    /// <summary>
    ///     Writes <paramref name="text" /> to <paramref name="fileName" /> in the save data folder, puts the volume back
    ///     and quits.
    /// </summary>
    public static void Quit(string fileName, string text)
    {
        if (_originalVolume is { } volume) Prefs.VolumeMaster = volume;
        var path = Path.Combine(GenFilePaths.SaveDataFolderPath, fileName);
        File.WriteAllText(path, text);
        Log.Message($"[Void.Harness] Done, wrote {path}");
        Root.Shutdown();
    }

    /// <summary>
    ///     Waits for the main menu, loads a save, and says when it is playing a map that has settled enough to use.
    ///     With the game's own <c>-quicktest</c> there is no menu and no save: it waits for the generated map instead.
    ///     Poll it once a frame from the step.
    /// </summary>
    public sealed class SaveLoader(string save, int frameLimit = 20000)
    {
        private int _frames;
        private bool _requested;

        /// <returns>True once the save is loaded and the game is playing with a map open.</returns>
        /// <exception cref="TimeoutException">The save did not load in time (the error is in the game log).</exception>
        public bool Poll()
        {
            var quickTest = Flag("quicktest");
            if (++_frames > frameLimit)
                throw new TimeoutException($"{(quickTest ? "The quick test map" : $"Game '{save}'")} did not load.");

            if (!_requested && !quickTest)
            {
                // Only once startup is over: defs loaded (DefOfs are null before) and no loading screen.
                if (Current.ProgramState != ProgramState.Entry || LongEventHandler.AnyEventNowOrWaiting) return false;
                _requested = true;
                _frames = 0;
                Log.Message($"[Void.Harness] Loading {save}.");
                GameDataSaveLoader.LoadGame(save);
                return false;
            }

            return Current.ProgramState == ProgramState.Playing && !LongEventHandler.AnyEventNowOrWaiting &&
                   Find.CurrentMap != null && Find.WindowStack != null;
        }
    }
}