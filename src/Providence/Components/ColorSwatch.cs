using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void;
using static Void.Styles;

namespace Providence.Components;

public static class ComponentColorSwatch
{
    private const float Size = 24f;

    private static readonly Style SwatchStyle = Box().Size(Size, Size).FlexNone();

    /// <summary>A small square showing a color, with a border so dark and light colors both stand out.</summary>
    public static UINode ColorSwatch(this UIBranch b, Color color, Action<Rect>? onHover = null,
        Style? style = null, string? id = null, [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        var key = UIBranch.ResolveKey(id, file, line);
        return b.Div(draw: r =>
        {
            Widgets.DrawLightHighlight(r);
            ProfilerGui.Fill(r.ContractedBy(GenUI.GapTiny), color);
            if (onHover != null && Mouse.IsOver(r)) onHover(r);
        }, style: style == null ? SwatchStyle : style.Merge(SwatchStyle), id: key);
    }
}
