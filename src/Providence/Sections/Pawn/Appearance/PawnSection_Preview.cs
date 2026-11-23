using Providence.Components;
using UnityEngine;
using Verse;
using Void;
using static Void.Styles;

namespace Providence;

public class PawnSection_Preview() : SectionWorker<Pawn>("Preview", SectionCategory.General)
{
    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(draw: r =>
        {
            Widgets.DrawLightHighlight(r);
            var r2 = r.ContractedBy(GenUI.GapTiny);
            GUI.BeginClip(r2);
            Widgets.ThingIcon(new Rect(Vector2.zero, r2.size), t);
            GUI.EndClip();
        }, style: Box().W(24).H(24));
        // b.PawnPortrait(t, zoom: 1.3f, style: Box().W(30));
    }
}