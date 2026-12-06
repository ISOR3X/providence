using Verse;
using Void;

namespace Providence;

/// <summary>
///     What the add picker shows under its table for the hediff that would be added: the body part, the one thing that
///     is chosen before a hediff is added and cannot be changed after.
/// </summary>
public static class HediffPanel
{
    private static readonly LayoutContainer Layout = LayoutContainer.Build(b => b.Section<HediffSection_Part>());

    public static void Draw(UIBranch b, Hediff h, IEditorContext ctx)
    {
        Layout.DrawRoot(b, h, ctx);
    }
}
