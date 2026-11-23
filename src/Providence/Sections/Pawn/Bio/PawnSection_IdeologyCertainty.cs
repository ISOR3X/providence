using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_IdeologyCertainty() : SectionWorker<Pawn>("Certainty", SectionCategory.General)
{
    public override int Order => 120;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.IdeologyActive && obj is Pawn { ideo.Ideo: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var percent = Mathf.RoundToInt(t.ideo.Certainty * 100f);
        b.LabeledWidget("Ideology certainty", b2 =>
        {
            b2.Div(b3 =>
            {
                b3.Slider(percent, v => t.ideo.certaintyInt = v / 100f, 0, 100, 5, style: Box().Flex1().H(Sizes.Control));
                b3.Text(t.ideo.Certainty.ToStringPercent(), style: Box().TextMiddle().TextEnd().W(10));
            }, style: Row().Gap(1).W(Sizes.ButtonWidth).JustifyBetween().ItemsCenter());
        }, labelWidth: 140f);
    }
}
