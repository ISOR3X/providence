using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence;

public class HediffSection_Info() : HediffSection("Info")
{
    public override int Order => 50;


    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            Action<Rect>? onHover = null;
            if (h.pawn != null) onHover = r => TooltipHandler.TipRegion(r, h.GetTooltip(h.pawn, false));
            Badge(b2, h.LabelCap, h.LabelColor, onHover: onHover);

            var c = h is { Part: not null, pawn: not null }
                ? HealthUtility.GetPartConditionLabel(h.pawn, h.Part).Second
                : HealthUtility.RedColor;

            Badge(b2, h.Part != null ? h.Part.LabelCap : "WholeBody".Translate(), c);
        }, style: Row(GenUI.GapTiny));
    }

    private static void Badge(UIBranch b, string text, Color color, Action<Rect>? onHover = null)
    {
        b.Div(b2 => { b2.Text(text, style: Box().Font(GameFont.Tiny)); },
            style: Box().SelfStart().PadX(GenUI.GapSmall),
            draw: r =>
            {
                Widgets.DrawRectFast(r, color with { a = 0.4f });
                if (onHover == null || !Mouse.IsOver(r)) return;
                Widgets.DrawHighlight(r);
                onHover(r);
            });
    }
}