using UnityEngine;
using Verse;
using Color = UnityEngine.Color;

namespace Void;

/// <summary>
///     Remembers when the outermost scroll view last took a wheel event. For a moment afterwards, nested scroll views and
///     wheel-driven inputs let the wheel pass, so one continuous scroll gesture is not stolen by whatever it sweeps over.
/// </summary>
public static class WheelLatch
{
    private const float HoldSeconds = 0.25f;
    private static float _last = float.NegativeInfinity;

    public static bool Active => Time.realtimeSinceStartup - _last < HoldSeconds;

    public static void Touch()
    {
        _last = Time.realtimeSinceStartup;
    }
}

public static class UIUtility
{
    public const float ScrollBarWidth = 16f;
    public const float ButtonHeight = 30f;

    public static string TruncateWithTooltip(this string label, Rect inRect, float padding = 16f)
    {
        var lineRect = inRect.TopPartPixels(Text.LineHeight);
        lineRect.y -= Text.LineHeight;
        if (Text.CalcSize(label).x > inRect.width - padding)
        {
            TooltipHandler.TipRegion(lineRect, label);
            return label.Truncate(inRect.width - padding);
        }

        return label;
    }

    public static void DefIconPreview(Rect inRect, Def def, Color? color = null, float scale = 1.1f)
    {
        color ??= Color.white;

        if (!Mouse.IsOver(inRect)) return;

        var r = new Rect(UI.MousePositionOnUI.x + 10f, UI.MousePositionOnUIInverted.y, 100f,
            100f + Text.LineHeight);
        Find.WindowStack.ImmediateWindow(12918217, r, WindowLayer.Super, () =>
        {
            var rect2 = r.AtZero();
            rect2.height -= Text.LineHeight;
            Widgets.DrawHighlight(rect2);
            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.LabelFit(new Rect(0.0f, rect2.yMax, rect2.width, Text.LineHeight), def.LabelCap);
            Text.Anchor = TextAnchor.UpperLeft;
            using (new GUIColor(color.Value))
            {
                Widgets.DefIcon(rect2, def, scale: scale);
            }
        });
    }

    /// <summary>
    ///     Steps <paramref name="value" /> with the scroll wheel, but only on purpose: the control must be focused or Ctrl
    ///     held, and the page must not have been scrolling a moment ago. Otherwise the wheel is left alone so it reaches
    ///     the scroll view underneath instead of being swallowed by whatever the cursor happens to cross.
    /// </summary>
    public static int IncrementWithScroll(Rect inRect, int value, bool focused, int? shiftIncrement = null)
    {
        if (!Mouse.IsOver(inRect)) return value;

        if (Event.current.type == EventType.ScrollWheel && (focused || Event.current.control) && !WheelLatch.Active)
        {
            var delta = Event.current.delta.y != 0
                ? Event.current.delta.y
                : Event.current.delta.x; // Windows detects shift + scroll as horizontal scroll.
            if (delta < 0)
                value += Event.current.shift && shiftIncrement != null ? shiftIncrement.Value : 1;
            else if (delta > 0)
                value -= Event.current.shift && shiftIncrement != null ? shiftIncrement.Value : 1;
            Event.current.Use();
        }

        return value;
    }
}