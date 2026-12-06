using Providence;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

public class PawnSection_IdeologyCertainty() : SectionWorker<Pawn>("Certainty")
{
    public override bool ShowFor(object obj)
    {
        return ModsConfig.IdeologyActive && obj is Pawn { ideo.Ideo: not null };
    }

    protected override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var percent = Mathf.RoundToInt(t.ideo.Certainty * 100f);
        b.FormField("Ideology certainty", b2 =>
        {
            b2.Div(b3 =>
                {
                    b3.Slider(percent, v => t.ideo.certaintyInt = v / 100f, 0, 100, 5,
                        style: Box().Flex1().H(UIUtility.ButtonHeight));
                    b3.Text(t.ideo.Certainty.ToStringPercent(), Box().Anchor(TextAnchor.MiddleRight).W(40f));
                },
                style: Row(GenUI.GapTiny).W(StandardComponentSize.ButtonWidth_Default).JustifyBetween()
                    .ItemsCenter());
        }, labelWidth: 140f);
    }
}