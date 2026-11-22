using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class ThingSection_StackCount() : ThingSection("Stack")
{
    public override int Order => 10;

    protected override bool Applies(Thing thing)
    {
        return thing.def.stackLimit > 1;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        b.LabeledWidget("Count", b2 => b2.InputNumber(t.stackCount, v => t.stackCount = v, 1, t.def.stackLimit));
    }
}
