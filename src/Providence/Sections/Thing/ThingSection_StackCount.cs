using Providence;
using Verse;
using Void;
using Void.Components;

public class ThingSection_StackCount() : ThingSection("Stack")
{
    protected override bool Applies(Thing thing)
    {
        return thing.def.stackLimit > 1;
    }

    protected override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        b.FormField("Count", b2 => b2.InputNumber(t.stackCount, v => t.stackCount = v, 1, t.def.stackLimit));
    }
}