using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using static Void.Native.NativeMethods;

namespace Void.Native;

/// <summary>
///     Measures the content of leaves for the native side. Nodes carry a hash of their <see cref="LeafContext" />
///     (<see cref="LeafContext.MeasureHash" />), and the native side caches sizes per hash, only calling
///     <see cref="Measure(uint, MeasureMode, float, MeasureSize*)" /> for a mode and width it has not seen for that
///     content.
///     Nothing is registered or released: the callback finds the content by the index of the record in the frame that
///     is being laid out.
/// </summary>
internal static unsafe class Measurer
{
    /// <summary>Kept in a static field so the delegate the native side holds is never collected.</summary>
    private static readonly void_set_measure_callback_callback_delegate Callback = Measure;

    /// <summary>Log.ErrorOnce identifies a message by a number; any number unique to this message will do.</summary>
    private static readonly int MeasureErrorKey = "Void.Native.Measurer.Measure".GetHashCode();

    /// <summary>
    ///     The frame being laid out, set around the native call that lays it out. Measure callbacks only happen
    ///     inside that call.
    /// </summary>
    internal static FrameBuffer? Frame;

    /// <summary>
    ///     What decides how big text is besides the text itself: the UI scale, whether the tiny font is drawn as the small
    ///     one, and the language, whose fonts may differ. It goes into every measure hash, so sizes measured under other
    ///     settings are not used.
    /// </summary>
    public static ulong Environment()
    {
        var scale = (ulong)BitConverter.SingleToInt32Bits(Prefs.UIScale);
        var tiny = Text.TinyFontSupported ? 1UL : 0UL;
        var language = (ulong)RuntimeHelpers.GetHashCode(LanguageDatabase.activeLanguage);
        return (((scale * 1099511628211UL) ^ tiny) * 1099511628211UL) ^ language;
    }

    /// <summary>
    ///     Installs the measure callback into the native side.
    /// </summary>
    public static void Install()
    {
        Check(void_set_measure_callback(Callback), nameof(void_set_measure_callback));
    }

    /// <summary>
    ///     Called from native code during layout. An exception must never unwind into Rust, so everything is caught.
    /// </summary>
    private static void Measure(uint record, MeasureMode mode, float width, MeasureSize* result)
    {
        try
        {
            // Get the content of the record and, if there is any, measure the size it requires.
            var size = Frame?.Contexts[record] is { } context ? Measure(context, mode, width) : Vector2.zero;
            *result = new MeasureSize { width = size.x, height = size.y };
        }
        catch (Exception e)
        {
            Log.ErrorOnce($"[{VoidMod.ModName}] Measuring text failed: {e}", MeasureErrorKey);
            *result = default;
        }
    }

    /// <summary>
    ///     Measuring logic. Based on LeafContext and other parameters, return the size needed to display the context.
    /// </summary>
    private static Vector2 Measure(LeafContext context, MeasureMode mode, float width)
    {
        var text = context.text!;
        using (new TextBlock(context.fontSize ?? GameFont.Small))
        {
            var size = Text.CalcSize(text);

            if (!(context.textWrap ?? true))
            {
                var w = mode is MeasureMode.Exact or MeasureMode.FitContent ? Mathf.Min(width, size.x) : size.x;
                return new Vector2(w, size.y);
            }

            switch (mode)
            {
                case MeasureMode.Exact:
                    return new Vector2(width, Text.CalcHeight(text, width));
                case MeasureMode.FitContent:
                {
                    var w = Mathf.Min(width, size.x);
                    return new Vector2(w, Text.CalcHeight(text, w));
                }
                case MeasureMode.MinContent:
                {
                    var w = text.Split(' ').Select(word => Text.CalcSize(word).x).Prepend(0f).Max();
                    return new Vector2(w, Text.CalcHeight(text, w));
                }
                default:
                    return size;
            }
        }
    }
}