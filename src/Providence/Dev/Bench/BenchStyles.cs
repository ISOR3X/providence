using System.Diagnostics;
using HarmonyLib;
using Void;

namespace Providence.Bench;

/// <summary>
///     Counts the Style objects built while a label is being measured, by the code that asked for them (the first
///     frame outside Styles, StyleBuilder and Style itself; a Style.Merge is shown as such, with its caller).
///     Walking the stack is slow, which is fine here: the numbers measured elsewhere are not taken while it runs
///     on the grid, and the editor's frame times are read from the runs that do not use it (see -VoidBenchStyles).
/// </summary>
internal static class BenchStyles
{
    private static readonly Dictionary<string, Dictionary<string, int>> Counts = new();
    private static readonly Dictionary<string, int> Frames = new();
    private static volatile string? _label;

    /// <summary>Size in bytes of one Style object, measured.</summary>
    public static long StyleBytes { get; private set; }

    public static string? Label
    {
        get => _label;
        set => _label = value;
    }

    public static void Install(Harmony harmony)
    {
        // The first Style also pays for type initialisation, which inflated this to 704 B once; measure the second.
        _ = new Style();
        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = new Style();
        StyleBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        harmony.Patch(AccessTools.Constructor(typeof(Style), Type.EmptyTypes),
            new HarmonyMethod(typeof(BenchStyles), nameof(CtorPrefix)));
    }

    public static void CountFrame(string label)
    {
        Frames[label] = Frames.GetValueOrDefault(label) + 1;
    }

    private static void CtorPrefix()
    {
        var label = _label;
        if (label == null) return;

        var merged = false;
        var site = "?";
        foreach (var frame in new StackTrace(0, false).GetFrames())
        {
            var method = frame.GetMethod();
            var type = method?.DeclaringType;
            if (type == null || type == typeof(BenchStyles) || (type == typeof(Style) && method!.Name != "Merge") ||
                type == typeof(Styles) || type == typeof(StyleBuilder)) continue;
            if (type == typeof(Style))
            {
                merged = true;
                continue;
            }

            site = $"{(merged ? "Merge <- " : "")}{type.FullName}.{method!.Name}";
            break;
        }

        lock (Counts)
        {
            if (!Counts.TryGetValue(label, out var sites)) Counts[label] = sites = new Dictionary<string, int>();
            sites[site] = sites.GetValueOrDefault(site) + 1;
        }
    }

    public static IEnumerable<string> Report(string label, int top)
    {
        lock (Counts)
        {
            if (!Counts.TryGetValue(label, out var sites)) return [];
            var frames = Math.Max(1, Frames.GetValueOrDefault(label));
            var total = sites.Values.Sum() / (double)frames;
            var lines = new List<string>
            {
                $"{label}: {total:0.0} styles/frame = {total * StyleBytes / 1024.0:0.0} KB/frame ({StyleBytes} B each)"
            };
            lines.AddRange(sites.OrderByDescending(p => p.Value).Take(top)
                .Select(p => $"  {p.Value / (double)frames,6:0.0}/frame  {p.Key}"));
            return lines;
        }
    }
}