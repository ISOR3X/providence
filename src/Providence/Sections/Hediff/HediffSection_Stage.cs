using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

public class HediffSection_Stage() : HediffSection("Stage")
{
    public override int Order => 10;

    // One stage has nothing to change.
    protected override bool Applies(Hediff h)
    {
        return h.def.stages is { Count: > 1 };
    }

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var live = !ctx.IsDraft;
        // A level's stages are its levels, which the slider sets.
        var disabled = h is Hediff_Level;
        b.LabeledWidget("Stage", w => w.Button(HediffEditor.StageLabel(h.def, h.CurStageIndex),
                onClick: _ => HediffEditor.OpenStageMenu(h, live), disabled: disabled,
                style: Box().Width(HediffEditor.PickerWidth)),
            labelWidth: StandardComponentSize.LabelSpacing_Default, disabled: disabled,
            onHover: HediffEditor.Why(disabled ? "A level's stages are its levels: set it with the level slider." : null));
    }
}
