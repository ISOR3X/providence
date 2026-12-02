using Verse;
using Void;

namespace Providence;

/// <summary>
///     What the add picker shows under its table for the hediff that would be added: the body part, the one thing that
///     is chosen before a hediff is added and cannot be changed after.
/// </summary>
public static class HediffPanel
{
    public static void Draw(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var scope = new LayoutScope(h, ctx, SectionCategory.Health,
            [.. SectionWorker.For(h).OfType<HediffSection>()]);
        LayoutBranch.Root(b, scope).Section<HediffSection_Part>();
    }
}
