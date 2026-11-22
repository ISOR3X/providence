#pragma warning disable CS0649 // The stand-in struct mirrors Style's fields; most are never written here.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using Verse;
using Void;
using Void.Native;
using static Void.Native.NativeMethods;

namespace Providence.Bench;

/// <summary>
///     What building styles costs in time, allocation and GC pauses: the real class-based <see cref="Style" /> against
///     a struct stand-in with the same fields, running the same five-step chain (the shape of
///     <c>Box().Flex().WidthFull().Height(24f).Shrink(0f)</c>) 200 times per round, which is about what the editor's
///     general tab builds per frame. Results are per round (= per frame).
/// </summary>
internal static class BenchStyleMicro
{
    private const int PerFrame = 200;
    private const int Rounds = 3000;
    private const int Keep = 50;

    private static readonly Style[] KeepClass = new Style[Keep];
    private static readonly StyleV[] KeepStruct = new StyleV[Keep];
    private static long _sink;

    public static string Run()
    {
        var text = new StringBuilder();
        text.AppendLine($"StyleDesc = {Unsafe.SizeOf<StyleDesc>()} B, struct stand-in = {Unsafe.SizeOf<StyleV>()} B");

        for (var i = 0; i < 300; i++)
        {
            ClassRound();
            StructRound();
        }

        // Twice each, interleaved, so drift hits both.
        text.AppendLine(Measure("class Style, 5-step chain", ClassRound));
        text.AppendLine(Measure("struct Style, 5-step chain (by value)", StructRound));
        text.AppendLine(Measure("class Style, 5-step chain", ClassRound));
        text.AppendLine(Measure("struct Style, 5-step chain (by value)", StructRound));
        text.AppendLine($"(sink {_sink})");
        return text.ToString();
    }

    private static string Measure(string name, Action round)
    {
        GC.Collect();
        var gen0 = GC.CollectionCount(0);
        var pause = GC.GetTotalPauseDuration();
        var alloc = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        for (var i = 0; i < Rounds; i++) round();
        var ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        alloc = GC.GetAllocatedBytesForCurrentThread() - alloc;
        pause = GC.GetTotalPauseDuration() - pause;
        return $"  {name}: {ms * 1000 / Rounds:0.0} us/frame, {alloc / 1024.0 / Rounds:0.0} KB/frame, " +
               $"gen0 GCs {GC.CollectionCount(0) - gen0}, GC pause {pause.TotalMilliseconds * 1000 / Rounds:0.00} us/frame";
    }

    private static void ClassRound()
    {
        for (var j = 0; j < PerFrame; j++)
            KeepClass[j % Keep] = Styles.Box().Flex().WidthFull().Height(24f).Shrink(0f);
        _sink += (long)(KeepClass[0].height?.value ?? 0f);
    }

    private static void StructRound()
    {
        for (var j = 0; j < PerFrame; j++)
            KeepStruct[j % Keep] = StyleVBuilder.Shrink(
                StyleVBuilder.Height(StyleVBuilder.WidthFull(StyleVBuilder.Flex(default)), 24f), 0f);
        _sink += KeepStruct[0].version;
    }

    /// <summary>The fields of <see cref="Style" />, as a struct.</summary>
    private struct StyleV
    {
        public TaffyTrackSizingFunction[]? gridAutoColumns, gridAutoRows, gridTemplateColumns, gridTemplateRows;
        public Color? backgroundColor, color;
        public StyleDesc desc;
        public GameFont? fontSize;
        public TextAnchor? textAnchor;
        public int version;
        public bool? wordWrap;
    }

    private static class StyleVBuilder
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static StyleV Flex(StyleV s)
        {
            s.version++;
            s.desc.set_mask |= STYLE_SET_DISPLAY;
            s.desc.display = (uint)TaffyDisplay.Flex;
            return s;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static StyleV WidthFull(StyleV s)
        {
            s.version++;
            s.desc.set_mask |= STYLE_SET_WIDTH;
            s.desc.width = Dimension.Percent(1f);
            return s;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static StyleV Height(StyleV s, float h)
        {
            s.version++;
            s.desc.set_mask |= STYLE_SET_HEIGHT;
            s.desc.height = h;
            return s;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static StyleV Shrink(StyleV s, float v)
        {
            s.version++;
            s.desc.set_mask |= STYLE_SET_FLEX_SHRINK;
            s.desc.flex_shrink = v;
            return s;
        }
    }
}
