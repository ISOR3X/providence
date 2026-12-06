using System.Diagnostics;
using System.Diagnostics.Tracing;
using HarmonyLib;
using Void;

namespace Providence.Bench;

/// <summary>
///     Splits a UITree's cost into its phases (Build: the managed description of the frame, LayOut: the native
///     layout call, Draw: the loop over the nodes) with the time and bytes allocated in each, summed over the events
///     of a frame. Patched on from outside so Void itself carries no measuring code.
/// </summary>
internal static class BenchPhases
{
    public const int Build = 0, LayOut = 1, Draw = 2;

    public static readonly double[] Ms = new double[3];
    public static readonly long[] Bytes = new long[3];
    private static readonly long[] StartTicks = new long[3];
    private static readonly long[] StartBytes = new long[3];

    public static void Install(Harmony harmony)
    {
        Patch(harmony, "Build", nameof(BuildPre), nameof(BuildPost));
        Patch(harmony, "LayOut", nameof(LayOutPre), nameof(LayOutPost));
        Patch(harmony, "DrawNodes", nameof(DrawPre), nameof(DrawPost));
    }

    private static void Patch(Harmony harmony, string method, string pre, string post)
    {
        harmony.Patch(AccessTools.Method(typeof(UITree), method),
            new HarmonyMethod(typeof(BenchPhases), pre), new HarmonyMethod(typeof(BenchPhases), post));
    }

    public static void Reset()
    {
        Array.Clear(Ms);
        Array.Clear(Bytes);
    }

    private static void Begin(int phase)
    {
        StartBytes[phase] = GC.GetAllocatedBytesForCurrentThread();
        StartTicks[phase] = Stopwatch.GetTimestamp();
    }

    private static void End(int phase)
    {
        Ms[phase] += (Stopwatch.GetTimestamp() - StartTicks[phase]) * 1000.0 / Stopwatch.Frequency;
        Bytes[phase] += GC.GetAllocatedBytesForCurrentThread() - StartBytes[phase];
    }

    private static void BuildPre()
    {
        Begin(Build);
    }

    private static void BuildPost()
    {
        End(Build);
    }

    private static void LayOutPre()
    {
        Begin(LayOut);
    }

    private static void LayOutPost()
    {
        End(LayOut);
    }

    private static void DrawPre()
    {
        Begin(Draw);
    }

    private static void DrawPost()
    {
        End(Draw);
    }
}

/// <summary>
///     Which types the runtime allocates while a run is measured, from its sampled GCAllocationTick events (one about
///     every 100 KB allocated). The same data the Frame Profiler's allocation tracking draws on, but scriptable.
///     Events arrive on another thread a little late, so a run is only closed after a short wait.
/// </summary>
internal sealed class AllocSampler : EventListener
{
    private readonly Dictionary<string, Dictionary<string, long>> _byLabel = new();
    private volatile string? _label;

    /// <summary>Allocation attributed to this label from now on; null stops collecting.</summary>
    public string? Label
    {
        get => _label;
        set => _label = value;
    }

    protected override void OnEventSourceCreated(EventSource source)
    {
        if (source.Name == "Microsoft-Windows-DotNETRuntime")
            EnableEvents(source, EventLevel.Verbose, (EventKeywords)0x1); // GC
    }

    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        var label = _label;
        if (label == null || e.EventName == null || !e.EventName.StartsWith("GCAllocationTick")) return;
        if (e.Payload == null || e.PayloadNames == null) return;

        var name = e.PayloadNames.IndexOf("TypeName");
        var amount = e.PayloadNames.IndexOf("AllocationAmount64");
        if (name < 0 || amount < 0) return;

        var type = e.Payload[name] as string ?? "?";
        var bytes = Convert.ToInt64(e.Payload[amount]);
        lock (_byLabel)
        {
            if (!_byLabel.TryGetValue(label, out var types)) _byLabel[label] = types = new Dictionary<string, long>();
            types[type] = types.GetValueOrDefault(type) + bytes;
        }
    }

    /// <summary>The types sampled under a label, largest first, with their share of the total.</summary>
    public IEnumerable<string> Top(string label, int count)
    {
        lock (_byLabel)
        {
            if (!_byLabel.TryGetValue(label, out var types) || types.Count == 0) return ["  (no samples)"];
            var total = (double)types.Values.Sum();
            return types.OrderByDescending(p => p.Value).Take(count)
                .Select(p => $"  {p.Value * 100.0 / total,5:0.0}%  {p.Key}").ToList();
        }
    }
}