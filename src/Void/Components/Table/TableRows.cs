using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Void.Components;

public static partial class ComponentTable
{
    /// <summary>
    ///     The standard way a row is painted, in pieces for a <see cref="TableOptions{TRow}.DrawRow" /> that wants some
    ///     of it. The table's simple overload does all of it.
    /// </summary>
    public static class TableRows
    {
        /// <summary>
        ///     The selection, or else the zebra stripe of odd rows.
        /// </summary>
        public static void PaintBackground(Rect r, int index, bool selected)
        {
            if (selected) Widgets.DrawHighlightSelected(r);
            else if (index % 2 == 1) Widgets.DrawLightHighlight(r);
        }

        /// <summary>
        ///     The hover highlight and the hover sound. Call it for every row, hovered or not: the sound plays when the
        ///     hovered region's position in this frame's list changes, which only differs between rows if the rows before
        ///     it are in the list too.
        /// </summary>
        public static void PaintHover(Rect r)
        {
            Widgets.DrawHighlightIfMouseover(r);
            MouseoverSounds.DoRegion(r);
        }

        /// <summary>
        ///     Background, then hover.
        /// </summary>
        public static void Paint(Rect r, int index, bool selected)
        {
            PaintBackground(r, index, selected);
            PaintHover(r);
        }
    }
}
