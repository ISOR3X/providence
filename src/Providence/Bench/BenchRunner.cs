using System.Diagnostics;
using System.Globalization;
using System.Text;
using HarmonyLib;
using UnityEngine;
using Verse;
using Void;

namespace Providence.Bench;

/// <summary>
///     Unattended performance runs (<c>-VoidBench</c>, with <c>-NoWindow</c>: <c>-Headless</c> fires no OnGUI events).
///     Stage 1 draws the same grid with vanilla widgets and with Void, on real Layout and Repaint events from a
///     Root.OnGUI postfix, in the order vanilla, Void, Void, vanilla so drift hits both about equally. Stage 2
///     (<c>-VoidBenchEditor</c>, optionally <c>-VoidBenchSave=Name</c>) loads a save and measures the real editor window
///     on each of its tabs. Results go to VoidBench.txt in the save data folder and the game quits.
/// </summary>
internal static class BenchRunner
{
    private const int WarmupFrames = 60;
    private const int MeasuredFrames = 240;
    private const int WaitFramesLimit = 20000;
    private static readonly Rect DrawRect = new(0f, 0f, 900f, 800f);

    private static readonly BenchCase[] Cases =
    [
        new("30x6 static", 30, 6, false),
        new("120x6 static", 120, 6, false),
        new("120x6 churn", 120, 6, true)
    ];

    private static readonly bool[] Order = [false, true, true, false]; // isVoid

    private static readonly List<Run> Runs = [];
    private static readonly List<Result> Results = [];
    private static readonly List<(string tab, Sample sample, int gen0)> EditorResults = [];
    private static readonly StringBuilder Notes = new();

    private static AllocSampler _sampler = null!;
    private static Stage _stage = Stage.Grid;
    private static int _runIndex = -1;
    private static IBenchScenario? _scenario;
    private static string[][] _cells = [];
    private static int _frame;
    private static double _layoutMs;
    private static long _frameAlloc;
    private static int _gcStart;
    private static Sample _current = new();
    private static bool _done;
    private static bool _microDone;
    private static float? _originalVolume;

    // Editor stage
    private static string _save = "";
    private static bool _loadRequested;
    private static int _waited;
    private static int _settled;
    private static List<string> _tabs = [];
    private static int _tabIndex = -1;
    private static Window? _editor;
    private static double _winMs;
    private static long _winAlloc, _winStartAlloc;
    private static long _winStartTicks;

    public static bool Requested => GenCommandLine.CommandLineArgPassed("VoidBench");

    public static void Install()
    {
        foreach (var c in Cases)
        foreach (var isVoid in Order)
            Runs.Add(new Run(c, isVoid));

        var harmony = new Harmony("providence.bench");
        harmony.Patch(AccessTools.Method(typeof(Root), nameof(Root.OnGUI)),
            postfix: new HarmonyMethod(typeof(BenchRunner), nameof(AfterOnGui)));
        harmony.Patch(AccessTools.Method(typeof(DevWindow), nameof(DevWindow.DoWindowContents), [typeof(Rect)]),
            new HarmonyMethod(typeof(BenchRunner), nameof(WindowPre)),
            new HarmonyMethod(typeof(BenchRunner), nameof(WindowPost)));
        BenchPhases.Install(harmony);
        _sampler = new AllocSampler();
        if (GenCommandLine.CommandLineArgPassed("VoidBenchStyles")) BenchStyles.Install(harmony);
        if (GenCommandLine.CommandLineArgPassed("VoidBenchBuild")) BenchBuildProfile.Install(harmony);

        _save = GenCommandLine.TryGetCommandLineArg("VoidBenchSave", out var save) ? save : "New Arrivals2";
        Log.Message($"[Providence.Bench] {Runs.Count} grid runs queued, editor stage " +
                    $"{(GenCommandLine.CommandLineArgPassed("VoidBenchEditor") ? $"on ({_save})" : "off")}.");
    }

    private static void WindowPre(Window __instance)
    {
        if (__instance != _editor) return;
        _winStartAlloc = GC.GetAllocatedBytesForCurrentThread();
        _winStartTicks = Stopwatch.GetTimestamp();
    }

    private static void WindowPost(Window __instance)
    {
        if (__instance != _editor) return;
        _winMs += (Stopwatch.GetTimestamp() - _winStartTicks) * 1000.0 / Stopwatch.Frequency;
        _winAlloc += GC.GetAllocatedBytesForCurrentThread() - _winStartAlloc;
    }

    private static void AfterOnGui()
    {
        if (_done || Event.current == null) return;
        var type = Event.current.type;
        if (type != EventType.Layout && type != EventType.Repaint) return;

        try
        {
            if (_stage == Stage.Grid) GridStep(type);
            else EditorStep(type);
        }
        catch (Exception e)
        {
            Log.Error($"[Providence.Bench] Aborted: {e}");
            Notes.AppendLine($"ABORTED: {e.GetType().Name}: {e.Message}");
            Finish();
        }
    }

    // ---- Stage 1: the grid -------------------------------------------------------------------------------------

    private static void GridStep(EventType type)
    {
        // Only once startup is over: defs loaded (DefOfs are null before) and no loading screen.
        if (_scenario == null && (Current.ProgramState != ProgramState.Entry || LongEventHandler.AnyEventNowOrWaiting))
            return;
        if (_originalVolume == null && GenCommandLine.CommandLineArgPassed("VoidBenchMute"))
        {
            // Master volume only: Prefs saves nothing for this setter, and it is put back before the game quits.
            _originalVolume = Prefs.VolumeMaster;
            Prefs.VolumeMaster = 0f;
        }

        if (_scenario == null && !_microDone && GenCommandLine.CommandLineArgPassed("VoidBenchMicro"))
        {
            _microDone = true;
            Notes.AppendLine("== Style construction micro-benchmark ==").Append(BenchStyleMicro.Run());
        }

        if (_scenario == null && !StartNextRun()) return;

        var run = Runs[_runIndex];
        if (type == EventType.Layout) run.Case.Churned(_cells, _frame);

        var alloc = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        _scenario!.Run(DrawRect);
        var ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        _frameAlloc += GC.GetAllocatedBytesForCurrentThread() - alloc;

        if (type == EventType.Layout)
        {
            _layoutMs = ms;
            return;
        }

        if (_frame++ >= WarmupFrames)
        {
            _current.Add(_layoutMs, ms, _frameAlloc, BenchPhases.Ms, BenchPhases.Bytes);
            _sampler.Label = $"{run.Case.Name} {(run.IsVoid ? "void" : "vanilla")}";
            if (run.IsVoid)
            {
                BenchBuildProfile.Label = _sampler.Label;
                BenchBuildProfile.CountFrame(_sampler.Label, BenchPhases.Ms[BenchPhases.Build]);
            }
        }

        _frameAlloc = 0;
        BenchPhases.Reset();

        if (_frame >= WarmupFrames + MeasuredFrames) FinishRun();
    }

    private static bool StartNextRun()
    {
        if (++_runIndex >= Runs.Count)
        {
            EndGrid();
            return false;
        }

        var run = Runs[_runIndex];
        _cells = run.Case.CreateCells();
        _scenario = run.IsVoid ? new VoidScenario(run.Case, _cells) : new VanillaScenario(run.Case, _cells);
        _frame = 0;
        _current = new Sample();
        _sampler.Label = null;
        BenchBuildProfile.Label = null;
        BenchPhases.Reset();
        GC.Collect();
        _gcStart = GC.CollectionCount(0);
        return true;
    }

    private static void FinishRun()
    {
        var run = Runs[_runIndex];
        Results.Add(new Result(run, _current, GC.CollectionCount(0) - _gcStart));
        _scenario!.Dispose();
        _scenario = null;
        Thread.Sleep(400); // Lets the sampler's events for this run arrive before the label changes.
    }

    private static void EndGrid()
    {
        _sampler.Label = null;
        if (GenCommandLine.CommandLineArgPassed("VoidBenchEditor")) _stage = Stage.Editor;
        else Finish();
    }

    // ---- Stage 2: the editor on a loaded save ------------------------------------------------------------------

    private static void EditorStep(EventType type)
    {
        if (_editor == null)
        {
            WaitForGameAndOpenEditor(type);
            return;
        }

        if (type == EventType.Layout)
        {
            _layoutMs = _winMs;
            _frameAlloc += _winAlloc;
            _winMs = 0;
            _winAlloc = 0;
            return;
        }

        var repaintMs = _winMs;
        _frameAlloc += _winAlloc;
        _winMs = 0;
        _winAlloc = 0;

        if (_tabIndex < 0) NextTab(); // The window has been drawn once: start with its first tab.
        else if (_settled < WarmupFrames) _settled++; // After switching tab.
        else
        {
            _current.Add(_layoutMs, repaintMs, _frameAlloc, BenchPhases.Ms, BenchPhases.Bytes);
            _sampler.Label = $"editor: {_tabs[_tabIndex]}";
            BenchStyles.Label = _sampler.Label;
            BenchBuildProfile.Label = _sampler.Label;
            BenchBuildProfile.CountFrame(_sampler.Label, BenchPhases.Ms[BenchPhases.Build]);
            BenchStyles.CountFrame(_sampler.Label);
            if (_current.Frame.Count >= MeasuredFrames)
            {
                EditorResults.Add((_tabs[_tabIndex], _current, GC.CollectionCount(0) - _gcStart));
                Thread.Sleep(400);
                NextTab();
            }
        }

        _frameAlloc = 0;
        BenchPhases.Reset();
    }

    private static void NextTab()
    {
        _sampler.Label = null;
        BenchStyles.Label = null;
        BenchBuildProfile.Label = null;
        if (++_tabIndex >= _tabs.Count)
        {
            Finish();
            return;
        }

        AccessTools.Field(typeof(Window_Editor), "_tabId").SetValue(null, _tabs[_tabIndex]);
        _settled = 0;
        _current = new Sample();
        GC.Collect();
        _gcStart = GC.CollectionCount(0);
    }

    private static void WaitForGameAndOpenEditor(EventType type)
    {
        if (type != EventType.Layout) return;
        if (++_waited > WaitFramesLimit) throw new TimeoutException($"Game '{_save}' did not finish loading.");

        if (!_loadRequested)
        {
            if (Current.ProgramState != ProgramState.Entry || LongEventHandler.AnyEventNowOrWaiting) return;
            _loadRequested = true;
            Log.Message($"[Providence.Bench] Loading {_save}.");
            GameDataSaveLoader.LoadGame(_save);
            _waited = 0;
            return;
        }

        if (Current.ProgramState != ProgramState.Playing || LongEventHandler.AnyEventNowOrWaiting ||
            Find.CurrentMap == null || Find.WindowStack == null) return;

        // Let the map settle: the first frames after a load are not representative.
        if (_settled++ < 180) return;
        _settled = 0;

        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        var pawn = Find.CurrentMap.mapPawns.FreeColonists.FirstOrDefault()
                   ?? Find.CurrentMap.mapPawns.AllPawnsSpawned.FirstOrDefault();
        if (pawn == null) throw new InvalidOperationException("The save has no pawn to open the editor on.");

        _tabs = SectionWorker.ForCategorised(pawn).Select(g => g.Key.Id).ToList();
        // What Window_Editor does on every frame to find its tabs.
        for (var i = 0; i < 200; i++) SectionWorker.ForCategorised(pawn).ToList();
        var categorised = Stopwatch.GetTimestamp();
        const int categoriseRuns = 2000;
        var categoriseBytes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < categoriseRuns; i++) SectionWorker.ForCategorised(pawn).ToList();
        categoriseBytes = GC.GetAllocatedBytesForCurrentThread() - categoriseBytes;
        Notes.AppendLine($"SectionWorker.ForCategorised(pawn).ToList(): " +
                         $"{(Stopwatch.GetTimestamp() - categorised) * 1e6 / Stopwatch.Frequency / categoriseRuns:0.0} us, " +
                         $"{categoriseBytes / 1024.0 / categoriseRuns:0.0} KB per call");
        Notes.AppendLine($"Editor target: {pawn.LabelShort} ({pawn.GetType().Name}); tabs: {string.Join(", ", _tabs)}");
        var window = new Window_Editor(pawn);
        _editor = window;
        Find.WindowStack.Add(window);
        _tabIndex = -1;
        _frameAlloc = 0;
        _winMs = 0;
        _winAlloc = 0;
    }

    // ---- Output ------------------------------------------------------------------------------------------------

    private static void Finish()
    {
        _done = true;
        _sampler.Label = null;
        var text = new StringBuilder();
        text.AppendLine("== Grid: vanilla vs Void (ms per event; alloc per frame) ==");
        text.AppendLine(Sample.Header);
        foreach (var c in Cases)
        foreach (var isVoid in new[] { false, true })
        {
            var group = Results.Where(r => r.Run.Case == c && r.Run.IsVoid == isVoid).ToList();
            var s = Sample.Merge(group.Select(g => g.Sample));
            text.AppendLine(s.Row($"{c.Name} {(isVoid ? "void" : "vanilla")}", group.Sum(g => g.Gen0)));
        }

        if (EditorResults.Count > 0)
        {
            text.AppendLine().AppendLine("== Editor, per tab ==");
            text.AppendLine(Sample.Header);
            foreach (var (tab, sample, gen0) in EditorResults) text.AppendLine(sample.Row(tab, gen0));
        }

        text.AppendLine().AppendLine("== Allocated types (sampled, share of bytes) ==");
        foreach (var label in AllLabels())
        {
            text.AppendLine(label);
            foreach (var line in _sampler.Top(label, 8)) text.AppendLine(line);
        }

        if (GenCommandLine.CommandLineArgPassed("VoidBenchStyles"))
        {
            text.AppendLine().AppendLine("== Style objects built, by caller (timings in this run are inflated by the stack walks) ==");
            foreach (var (tab, _, _) in EditorResults)
            foreach (var line in BenchStyles.Report($"editor: {tab}", 10))
                text.AppendLine(line);
        }

        if (GenCommandLine.CommandLineArgPassed("VoidBenchBuild"))
        {
            text.AppendLine().AppendLine("== Build profile (timers add overhead: compare shares, not absolute us) ==");
            var labels = Cases.Where(c => c.Rows > 0).Select(c => $"{c.Name} void")
                .Concat(EditorResults.Select(r => $"editor: {r.tab}"));
            foreach (var line in BenchBuildProfile.Report(labels)) text.AppendLine(line);
        }

        if (Notes.Length > 0) text.AppendLine().Append(Notes);

        var path = Path.Combine(GenFilePaths.SaveDataFolderPath, "VoidBench.txt");
        if (_originalVolume is { } volume) Prefs.VolumeMaster = volume;
        File.WriteAllText(path, text.ToString());
        Log.Message($"[Providence.Bench] Done, wrote {path}\n{text}");
        Root.Shutdown();
    }

    private static IEnumerable<string> AllLabels()
    {
        foreach (var c in Cases)
        foreach (var impl in new[] { "vanilla", "void" })
            yield return $"{c.Name} {impl}";
        foreach (var (tab, _, _) in EditorResults) yield return $"editor: {tab}";
    }

    private enum Stage
    {
        Grid,
        Editor
    }

    private sealed record Run(BenchCase Case, bool IsVoid);

    private sealed record Result(Run Run, Sample Sample, int Gen0);

    private sealed class Sample
    {
        public const string Header =
            "name | frame med | frame p95 | layout-event med | repaint-event med | build | native layout | draw | alloc KB/frame | build KB | gen0 GCs";

        public readonly List<double> Alloc = [];
        public readonly List<double> Build = [];
        public readonly List<double> BuildKb = [];
        public readonly List<double> Draw = [];
        public readonly List<double> Frame = [];
        public readonly List<double> Layout = [];
        public readonly List<double> NativeLayout = [];
        public readonly List<double> Repaint = [];

        public void Add(double layoutMs, double repaintMs, long alloc, double[]? phaseMs = null,
            long[]? phaseBytes = null)
        {
            Layout.Add(layoutMs);
            Repaint.Add(repaintMs);
            Frame.Add(layoutMs + repaintMs);
            Alloc.Add(alloc);
            Build.Add(phaseMs?[BenchPhases.Build] ?? 0);
            NativeLayout.Add(phaseMs?[BenchPhases.LayOut] ?? 0);
            Draw.Add(phaseMs?[BenchPhases.Draw] ?? 0);
            BuildKb.Add((phaseBytes?[BenchPhases.Build] ?? 0) / 1024.0);
        }

        public static Sample Merge(IEnumerable<Sample> samples)
        {
            var merged = new Sample();
            foreach (var s in samples)
            {
                merged.Layout.AddRange(s.Layout);
                merged.Repaint.AddRange(s.Repaint);
                merged.Frame.AddRange(s.Frame);
                merged.Alloc.AddRange(s.Alloc);
                merged.Build.AddRange(s.Build);
                merged.NativeLayout.AddRange(s.NativeLayout);
                merged.Draw.AddRange(s.Draw);
                merged.BuildKb.AddRange(s.BuildKb);
            }

            return merged;
        }

        public string Row(string name, int gen0)
        {
            return string.Join(" | ", name, F(Percentile(Frame, 0.5)), F(Percentile(Frame, 0.95)),
                F(Percentile(Layout, 0.5)), F(Percentile(Repaint, 0.5)), F(Percentile(Build, 0.5)),
                F(Percentile(NativeLayout, 0.5)), F(Percentile(Draw, 0.5)), F(Alloc.Average() / 1024.0),
                F(BuildKb.Average()), gen0.ToString(CultureInfo.InvariantCulture));
        }

        private static string F(double v)
        {
            return v.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static double Percentile(List<double> values, double p)
        {
            if (values.Count == 0) return 0;
            var sorted = values.OrderBy(v => v).ToList();
            return sorted[Math.Min(sorted.Count - 1, (int)(p * sorted.Count))];
        }
    }
}
