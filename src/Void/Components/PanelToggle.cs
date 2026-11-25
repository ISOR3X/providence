using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

/// <summary>The edge of a window that a panel sits against.</summary>
public enum PanelSide
{
    Left,
    Right,
    Bottom
}

public static partial class Components
{
    private const float PanelToggleWidth = 26f;
    private const float PanelToggleHeight = 20f;

    // The drawn window: its outline is this big, the panel is a filled strip along one side of it.
    private const float GlyphWidth = 14f;
    private const float GlyphHeight = 11f;
    private const float GlyphPanel = 5f;

    private static readonly Style PanelToggleStyle = Box().Size(PanelToggleWidth, PanelToggleHeight).FlexNone();

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A small button for showing and hiding a panel, drawn as a window with the panel's side filled in while it is
        ///     open (like the ones in an IDE's status bar). The caller owns whether the panel is <paramref name="open" />.
        /// </summary>
        public UINode PanelToggle(PanelSide side, bool open, Action<bool> onToggle, string? tooltip = null,
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var node = branch.Div(draw: r =>
            {
                Widgets.DrawHighlightIfMouseover(r);
                MouseoverSounds.DoRegion(r);
                DrawPanelGlyph(r, side, open);
            }, style: style == null ? PanelToggleStyle : style.Merge(PanelToggleStyle), id: key);

            node.OnClick(_ =>
            {
                (open ? SoundDefOf.Tick_High : SoundDefOf.Tick_Low).PlayOneShotOnCamera();
                onToggle(!open);
            });
            if (tooltip != null) node.Tooltip(tooltip);
            return node;
        }
    }

    private static void DrawPanelGlyph(Rect cell, PanelSide side, bool open)
    {
        var color = open ? ProfilerGui.TextMain : ProfilerGui.TextDim;
        var frame = new Rect(0f, 0f, GlyphWidth, GlyphHeight).CenteredOnXIn(cell).CenteredOnYIn(cell);

        // Whole pixels, or the one pixel lines come out blurred.
        frame.x = Mathf.Round(frame.x);
        frame.y = Mathf.Round(frame.y);

        var panel = side switch
        {
            PanelSide.Left => frame.LeftPartPixels(GlyphPanel),
            PanelSide.Right => frame.RightPartPixels(GlyphPanel),
            _ => frame.BottomPartPixels(GlyphPanel - 1f)
        };

        using (new GUIColor(color))
        {
            if (open) Widgets.DrawBoxSolid(panel, color with { a = 0.8f });
            Widgets.DrawBox(frame);
        }
    }
}
