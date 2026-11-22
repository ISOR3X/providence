using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;

namespace Providence;

public class HediffSection_Severity() : HediffSection("Severity")
{
    public override int Order => 20;

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var live = !ctx.IsDraft;
        var edit = HediffEditor.EditOf(h, live);
        var reason = !HediffEditor.HasSeverity(h) ? "An implant, added part or missing part has no severity."
            : !live && h is Hediff_Level ? "A level can be set once the hediff is added."
            : null;
        b.LabeledSlider(SeverityLabel(h), Mathf.Clamp(edit.Value, edit.Min, edit.Max),
            edit.Set, edit.Min, edit.Max, formatValue: v => v + edit.Suffix, disabled: reason != null,
            onHover: HediffEditor.Why(reason));
    }

    /// <summary>"Level" for a level, "Tolerance" for a drug tolerance (its severity is the tolerance), else "Severity".</summary>
    private static string SeverityLabel(Hediff h)
    {
        if (h is Hediff_Level) return "Level";
        return h.def.CompProps<HediffCompProperties_DrugEffectFactor>() != null ? "Tolerance" : "Severity";
    }
}
