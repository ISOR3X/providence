using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence.Components;

/// <summary>The look of the small tag-like boxes (traits, abilities) shown in a wrapping row.</summary>
internal static class Chips
{
    public const float Height = 24f;

    public static readonly Style Chip = Row(GenUI.GapTiny).ItemsCenter().Height(Height).PadX(5f);

    public static readonly Style Wrap = Row(new TaffyAxes(GenUI.GapTiny, GenUI.GapTiny)).FlexWrap().WidthFull();

    /// <summary>Background, and a highlight and tooltip while hovered; use as a chip's draw.</summary>
    public static void Draw(Rect r, string? tooltip)
    {
        Widgets.DrawRectFast(r, CharacterCardUtility.StackElementBackground);
        if (!Mouse.IsOver(r)) return;
        Widgets.DrawHighlight(r);
        if (tooltip != null) TooltipHandler.TipRegion(r, tooltip);
    }
}
