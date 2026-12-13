using System.Collections;
using System.Text;
using UnityEngine;
using Verse;
using static Void.Dev.Tests.TestAssert;

namespace Void.Dev.Tests;

/// <summary>
///     Unattended tests, run in a loaded game: <c>RimWorld.exe -NoWindow -VoidTests</c> (see
///     <c>scripts/run_tests.py</c>). <c>-VoidTestsSave=Name</c> picks the save, <c>-VoidTestsFilter=text</c> runs only
///     the suites or tests whose name has that text in it. The game is always muted. The results go to VoidTests.txt in
///     the save data folder, and the game quits.
///     <para>
///         Void's own suites are always there; a mod built on Void adds its own with <see cref="Register" />, from its
///         constructor.
///     </para>
/// </summary>
public static class TestRunner
{
    private static readonly List<Func<IEnumerable<TestCase>>> Suites =
    [
        HandlerTests.Cases, MaskingTests.Cases, LayerTests.Cases, StateTests.Cases, StyleTests.Cases,
        ShowcaseTests.Cases, DebugOverlayTests.Cases, WindowGripTests.Cases, ScrollViewTests.Cases,
        PopoverTests.Cases
    ];

    private static readonly List<Action> Setups = [];

    private static readonly StringBuilder Report = new();
    private static GameHarness.SaveLoader _loader = null!;
    private static bool _done;
    private static bool _started;
    private static List<TestCase>? _paintCases;
    private static readonly Queue<TestCase> SteppedCases = [];
    private static (TestCase testCase, IEnumerator steps)? _stepping;
    private static int _failures;

    public static bool Requested => GameHarness.Flag("VoidTests");

    /// <summary>Adds a suite to the run.</summary>
    /// <param name="setup">Runs once, before any test, when the save is loaded.</param>
    public static void Register(IEnumerable<Func<IEnumerable<TestCase>>> suites, Action? setup = null)
    {
        Suites.AddRange(suites);
        if (setup != null) Setups.Add(setup);
    }

    internal static void Install()
    {
        _loader = new GameHarness.SaveLoader(GameHarness.Arg("VoidTestsSave", "New Arrivals2"));
        GameHarness.EveryGuiEvent(Step);
        Application.logMessageReceived += (message, _, type) =>
        {
            if (type is LogType.Error or LogType.Exception) Errors.Add(message);
        };
    }

    private static void Step(EventType type)
    {
        if (_done) return;
        if (type == EventType.Repaint && _paintCases != null)
        {
            RunPaintCases();
            return;
        }

        if (type == EventType.Repaint && (_stepping != null || SteppedCases.Count > 0))
        {
            StepNext();
            return;
        }

        if (type != EventType.Layout || _started) return;
        GameHarness.Mute();

        try
        {
            if (!_loader.Poll()) return;
        }
        catch (TimeoutException e)
        {
            // The save did not load (the error is in the game log): do not hang forever.
            Finish(e.Message);
            return;
        }

        _started = true;
        try
        {
            RunAll();
            if (_paintCases == null && SteppedCases.Count == 0) Finish(null);
        }
        catch (Exception e)
        {
            Finish(e.ToString());
        }
    }

    private static void RunAll()
    {
        foreach (var setup in Setups) setup();

        var filter = GameHarness.Arg("VoidTestsFilter", "");
        var cases = Suites.SelectMany(s => s()).Where(c => Matches(c, filter)).ToList();
        if (cases.Count == 0) Fail("harness", $"no test matches the filter '{filter}'");
        foreach (var testCase in cases.Where(c => c.Steps != null)) SteppedCases.Enqueue(testCase);
        cases.RemoveAll(c => c.Steps != null);
        foreach (var testCase in cases.Where(c => !c.NeedsPaint)) Run(testCase);
        // Tests that draw UI need a real paint pass: the GUI clips and mouse position of a Layout event are not usable.
        var paint = cases.Where(c => c.NeedsPaint).ToList();
        if (paint.Count > 0) _paintCases = paint;
    }

    private static void RunPaintCases()
    {
        var cases = _paintCases!;
        _paintCases = null;
        try
        {
            foreach (var testCase in cases) Run(testCase);
            if (SteppedCases.Count == 0) Finish(null);
        }
        catch (Exception e)
        {
            Finish(e.ToString());
        }
    }

    private static bool Matches(TestCase c, string filter)
    {
        return filter.NullOrEmpty() || c.Suite.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
               c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private static void Run(TestCase testCase)
    {
        Problems.Clear();
        Errors.Clear();
        try
        {
            testCase.Run();
        }
        catch (Exception e)
        {
            Threw(e);
        }

        Conclude(testCase);
    }

    private static void StepNext()
    {
        if (_stepping == null)
        {
            Problems.Clear();
            Errors.Clear();
            var next = SteppedCases.Dequeue();
            _stepping = (next, next.Steps!());
        }

        var (testCase, steps) = _stepping.Value;
        try
        {
            if (steps.MoveNext()) return;
        }
        catch (Exception e)
        {
            Threw(e);
        }

        // Runs what the steps have in their finally blocks, also after one threw.
        (steps as IDisposable)?.Dispose();
        _stepping = null;
        Conclude(testCase);
        if (SteppedCases.Count == 0) Finish(null);
    }

    private static void Threw(Exception e)
    {
        var frames = (e.StackTrace ?? "").Split('\n').Take(4).Select(l => l.Trim());
        Problems.Add($"threw {e.GetType().Name}: {e.Message} at {string.Join(" < ", frames)}");
    }

    private static void Conclude(TestCase testCase)
    {
        foreach (var error in Errors) Problems.Add($"logged error: {error.Split('\n')[0]}");
        var name = $"{testCase.Suite}: {testCase.Name}";
        if (Problems.Count == 0) Report.AppendLine($"PASS  {name}");
        else Fail(name, string.Join("; ", Problems));
    }

    private static void Fail(string name, string why)
    {
        _failures++;
        Report.AppendLine($"FAIL  {name}: {why}");
    }

    private static void Finish(string? harnessFailure)
    {
        _done = true;
        if (harnessFailure != null) Fail("harness", harnessFailure);
        Report.AppendLine(_failures == 0 ? "ALL PASSED" : $"{_failures} FAILED");
        GameHarness.Quit("VoidTests.txt", Report.ToString());
    }
}