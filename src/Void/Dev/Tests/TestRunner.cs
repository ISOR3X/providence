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
        PopoverTests.Cases, SelectMenuTests.Cases, DropdownMenuTests.Cases
    ];

    private static readonly List<Action> Setups = [];

    private static readonly StringBuilder Report = new();
    private static GameHarness.SaveLoader _loader = null!;
    private static bool _done;

    /// <summary>The whole run, once the save is loaded: see <see cref="RunAll" />.</summary>
    private static IEnumerator? _run;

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
        if (_run != null)
        {
            if (type == EventType.Repaint) Advance();
            return;
        }

        if (type != EventType.Layout) return;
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

        _run = RunAll();
        Advance();
    }

    private static void Advance()
    {
        try
        {
            if (!_run!.MoveNext()) Finish(null);
        }
        catch (Exception e)
        {
            Finish(e.ToString());
        }
    }

    // Each yield waits for the next repaint.
    private static IEnumerator RunAll()
    {
        foreach (var setup in Setups) setup();

        var filter = GameHarness.Arg("VoidTestsFilter", "");
        var cases = Suites.SelectMany(s => s()).Where(c => Matches(c, filter)).ToList();
        if (cases.Count == 0) Fail("harness", $"no test matches the filter '{filter}'");
        foreach (var testCase in cases.Where(c => c.Steps == null && !c.NeedsPaint)) Run(testCase);

        // Tests that draw UI need a real paint pass: the GUI clips and mouse position of a Layout event are not usable.
        yield return null;
        foreach (var testCase in cases.Where(c => c.Steps == null && c.NeedsPaint)) Run(testCase);

        foreach (var testCase in cases.Where(c => c.Steps != null))
        {
            var steps = RunSteps(testCase);
            while (steps.MoveNext()) yield return null;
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

    /// <summary>A stepped test, one item for every repaint it waits for.</summary>
    private static IEnumerator RunSteps(TestCase testCase)
    {
        Problems.Clear();
        Errors.Clear();
        var steps = testCase.Steps!();
        while (true)
        {
            var wait = 0;
            try
            {
                if (steps.MoveNext()) wait = steps.Current as int? ?? 1;
            }
            catch (Exception e)
            {
                Threw(e);
            }

            if (wait == 0) break;
            for (var i = 0; i < wait; i++) yield return null;
        }

        // Runs what the steps have in their finally blocks, also after one threw.
        (steps as IDisposable)?.Dispose();
        Conclude(testCase);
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