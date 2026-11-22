using Providence.Components;
using RimWorld;
using UnityEngine;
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
        // A level's stages are its levels, which the slider sets.
        var disabled = h is Hediff_Level;
        b.LabeledWidget("Stage", w => w.Button(StageLabel(h.def, h.CurStageIndex),
                onClick: _ => OpenMenu(h), disabled: disabled,
                style: Box().Width(StandardComponentSize.ButtonWidth_Default)),
            labelWidth: StandardComponentSize.LabelSpacing_Default, disabled: disabled,
            onHover: Why(disabled ? "A level's stages are its levels: set it with the level slider." : null));
    }

    /// <summary>
    ///     A stage's label, or "Stage N" without one. Vanilla repeats labels (blood loss has two "minor"), so a label
    ///     shared with another stage gets its number to tell them apart.
    /// </summary>
    public static string StageLabel(HediffDef def, int index)
    {
        var stages = def.stages;
        var label = stages[index].label;
        if (label.NullOrEmpty()) return $"Stage {index + 1}";
        var text = label.CapitalizeFirst();
        return stages.Count(s => s.label == label) > 1 ? $"{text} ({index + 1})" : text;
    }

    private static void OpenMenu(Hediff h)
    {
        var current = h.CurStageIndex;
        Find.WindowStack.Add(new FloatMenu([
            .. h.def.stages.Select((_, i) =>
                new FloatMenuOption(StageLabel(h.def, i), i == current ? null : () => SetStage(h, i)))
        ]));
    }

    /// <summary>
    ///     Moves a hediff to the start of a stage. A stage is only the severity (or level) it falls in, so this is the
    ///     lowest one that is in it. What the stage does (a pregnancy's trimester message, say) happens as it would in
    ///     the game.
    /// </summary>
    private static void SetStage(Hediff h, int index)
    {
        var min = h.def.stages[index].minSeverity;
        if (h is Hediff_Level level) HediffSection_Severity.SetLevel(level, Mathf.Max(1, Mathf.CeilToInt(min)));
        // A severity of zero (a first stage) removes the hediff; the severity edit's own lowest is 1%.
        else
            HediffSection_Severity.SetSeverity(h, Mathf.Max(min, 0.01f),
                $"Moving {h.LabelCap} to {StageLabel(h.def, index)}");
    }
}
