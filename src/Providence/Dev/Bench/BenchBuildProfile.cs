using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using Void;

namespace Providence.Bench;

/// <summary>
///     Where a UITree build spends its time: Harmony timers around the per-node steps (key resolution, node table
///     lookups, frame buffer writes). What they do not cover (closures, builder lambdas, component code) shows up as
///     "the rest". The timers cost something themselves, so the cost of an empty patched call is measured and
///     subtracted, and the instrumented Build total is shown next to the normal one.
/// </summary>
internal static class BenchBuildProfile
{
    private const int ResolveKey = 0,
        Child = 1,
        Style = 2,
        Measure = 3,
        Open = 4,
        Close = 5,
        Sweep = 6,
        Begin = 7,
        Calib = 8;

    private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;

    private static readonly string[] Names =
    [
        "UIBranch.ResolveKey (call-site key)", "NodeTable.Child (path -> node key)", "NodeTable.Style (style compare)",
        "NodeTable.Measure (content compare)", "FrameBuffer.Open", "FrameBuffer.Close", "NodeTable.Sweep",
        "NodeTable.BeginFrame", "(empty patched call)"
    ];

    private static readonly long[] Start = new long[Names.Length];
    private static readonly Dictionary<string, Counters> ByLabel = new();
    private static volatile Counters? _current;

    public static string? Label
    {
        set
        {
            if (value == null)
            {
                _current = null;
                return;
            }

            if (!ByLabel.TryGetValue(value, out var counters)) ByLabel[value] = counters = new Counters();
            _current = counters;
        }
    }

    public static void Install(Harmony harmony)
    {
        var asm = typeof(UITree).Assembly;
        var nodeTable = asm.GetType("Void.Native.NodeTable")!;
        var frameBuffer = asm.GetType("Void.Native.FrameBuffer")!;

        Patch(harmony, typeof(UIBranch).GetMethod(nameof(UIBranch.ResolveKey))!, ResolveKey);
        Patch(harmony, AccessTools.Method(nodeTable, "Child"), Child);
        Patch(harmony, AccessTools.Method(nodeTable, "Style"), Style);
        Patch(harmony, AccessTools.Method(nodeTable, "Measure"), Measure);
        Patch(harmony, AccessTools.Method(frameBuffer, "Open"), Open);
        Patch(harmony, AccessTools.Method(frameBuffer, "Close"), Close);
        Patch(harmony, AccessTools.Method(nodeTable, "Sweep"), Sweep);
        Patch(harmony, AccessTools.Method(nodeTable, "BeginFrame"), Begin);
        Patch(harmony, typeof(BenchBuildProfile).GetMethod(nameof(EmptyCall))!, Calib);
    }

    private static void Patch(Harmony harmony, MethodBase method, int id)
    {
        harmony.Patch(method, new HarmonyMethod(typeof(BenchBuildProfile).GetMethod($"Pre{id}", Flags)),
            new HarmonyMethod(typeof(BenchBuildProfile).GetMethod($"Post{id}", Flags)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void EmptyCall()
    {
    }

    public static void CountFrame(string label, double buildMs)
    {
        if (!ByLabel.TryGetValue(label, out var c)) return;
        c.Frames++;
        c.BuildMs += buildMs;
    }

    public static IEnumerable<string> Report(IEnumerable<string> labels)
    {
        // What an empty patched call costs: the timers' own residue.
        Label = "calibration";
        for (var i = 0; i < 200_000; i++) EmptyCall();
        Label = null;
        var cal = ByLabel["calibration"];
        var perCall = cal.Ticks[Calib] * 1e9 / Stopwatch.Frequency / Math.Max(1, cal.Calls[Calib]); // ns

        var lines = new List<string> { $"timer residue per patched call: {perCall:0.0} ns (subtracted below)" };
        foreach (var label in labels)
        {
            if (!ByLabel.TryGetValue(label, out var c) || c.Frames == 0) continue;
            var f = (double)c.Frames;
            var sb = new StringBuilder();
            sb.AppendLine($"{label}: Build {c.BuildMs / f * 1000:0.0} us/frame (instrumented)");
            double covered = 0;
            for (var i = 0; i < Calib; i++)
            {
                var calls = c.Calls[i];
                if (calls == 0) continue;
                var us = (c.Ticks[i] * 1e9 / Stopwatch.Frequency - calls * perCall) / 1000.0 / f; // ticks -> ns -> us
                covered += us;
                sb.AppendLine(
                    $"  {us,7:0.0} us/frame  {calls / f,6:0.0} calls/frame  {us * 1000 * f / Math.Max(1, calls),6:0} ns/call  {Names[i]}");
            }

            sb.AppendLine(
                $"  {c.BuildMs / f * 1000 - covered,7:0.0} us/frame  the rest (closures, builders, components, timer calls outside the brackets)");
            lines.Add(sb.ToString().TrimEnd());
        }

        return lines;
    }

    private static void Enter(int id)
    {
        if (_current != null) Start[id] = Stopwatch.GetTimestamp();
    }

    private static void Exit(int id)
    {
        var c = _current;
        if (c == null) return;
        c.Ticks[id] += Stopwatch.GetTimestamp() - Start[id];
        c.Calls[id]++;
    }

    private static void Pre0()
    {
        Enter(0);
    }

    private static void Post0()
    {
        Exit(0);
    }

    private static void Pre1()
    {
        Enter(1);
    }

    private static void Post1()
    {
        Exit(1);
    }

    private static void Pre2()
    {
        Enter(2);
    }

    private static void Post2()
    {
        Exit(2);
    }

    private static void Pre3()
    {
        Enter(3);
    }

    private static void Post3()
    {
        Exit(3);
    }

    private static void Pre4()
    {
        Enter(4);
    }

    private static void Post4()
    {
        Exit(4);
    }

    private static void Pre5()
    {
        Enter(5);
    }

    private static void Post5()
    {
        Exit(5);
    }

    private static void Pre6()
    {
        Enter(6);
    }

    private static void Post6()
    {
        Exit(6);
    }

    private static void Pre7()
    {
        Enter(7);
    }

    private static void Post7()
    {
        Exit(7);
    }

    private static void Pre8()
    {
        Enter(8);
    }

    private static void Post8()
    {
        Exit(8);
    }

    private sealed class Counters
    {
        public readonly long[] Calls = new long[Names.Length];
        public readonly long[] Ticks = new long[Names.Length];
        public double BuildMs;
        public int Frames;
    }
}