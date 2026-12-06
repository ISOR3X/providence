using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private const float HamburgerWidth = 26f;
    private const float HamburgerHeight = 20f;

    // The drawn menu icon: three bars, this wide and this far apart (top to top).
    private const float HamburgerBarWidth = 12f;
    private const float HamburgerBarSpacing = 4f;

    private static readonly Style HamburgerStyle = Box().Size(HamburgerWidth, HamburgerHeight).FlexNone();

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A small button drawn as three bars (the icon of a menu), the same size as a <see cref="PanelToggle" /> so
        ///     the two sit side by side in a toolbar. <paramref name="onClick" /> is what opens the menu, such as a
        ///     <see cref="FloatMenu" /> with <see cref="FloatMenuOptionSubmenu" /> rows.
        /// </summary>
        public UINode HamburgerButton(Action onClick, Style? style = null, string? id = null,
            [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var node = branch.Div(draw: r =>
            {
                Widgets.DrawHighlightIfMouseover(r);
                MouseoverSounds.DoRegion(r);
                DrawHamburgerGlyph(r);
            }, style: style == null ? HamburgerStyle : style.Merge(HamburgerStyle), id: key);

            node.OnClick(_ =>
            {
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
                onClick();
            });
            return node;
        }
    }

    private static void DrawHamburgerGlyph(Rect cell)
    {
        var height = HamburgerBarSpacing * 2f + 1f;
        var bars = new Rect(0f, 0f, HamburgerBarWidth, height).CenteredOnXIn(cell).CenteredOnYIn(cell);

        // Whole pixels, or the one pixel bars come out blurred. Rounded down, like the window glyph of PanelToggle ends
        // up (Mathf.Round takes a half to the even number, which is down there): the two share a toolbar and a line.
        bars.x = Mathf.Floor(bars.x);
        bars.y = Mathf.Floor(bars.y);

        var color = Mouse.IsOver(cell) ? ProfilerGui.TextMain : ProfilerGui.TextDim;
        for (var i = 0; i < 3; i++)
            Widgets.DrawBoxSolid(new Rect(bars.x, bars.y + i * HamburgerBarSpacing, HamburgerBarWidth, 1f), color);
    }
}
