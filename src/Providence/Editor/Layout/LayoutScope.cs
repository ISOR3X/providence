using Verse;
using Providence.Components;
using Void;
using static Void.Styles;

namespace Providence;

/// <summary>
///     What one run of a layout draws: the object, and what its sections are drawn for.
/// </summary>
internal sealed class LayoutScope(object target, IEditorContext context)
{
    private static readonly Style BaseStyle = Column(GenUI.GapTiny);

    public object Target { get; } = target;
    public IEditorContext Context { get; } = context;

    /// <summary>
    ///     Draws <typeparamref name="TSection" />, if it applies to the target. Returns whether it was drawn. It has no
    ///     heading: put one over it where the layout wants one (<c>Group</c> of <see cref="LayoutBranch" />).
    /// </summary>
    internal bool Section<TSection>(UIBranch b, Style? style = null) where TSection : SectionWorker
    {
        if (SectionWorker.Of<TSection>() is not { } worker || !SectionGuard.Show(worker, Target)) return false;

        DrawWorker(b, worker, Target, Context, style);
        return true;
    }

    internal static void DrawWorker(UIBranch b, SectionWorker worker, object target, IEditorContext ctx, Style? style)
    {
        // Component state is keyed by call site, and sections that share a base class share their call sites (the style
        // item tables, the thing tables). Each section gets a node of its own to keep them apart: two of them in one
        // parent would otherwise share a table's state, even of another row type.
        b.Div(b2 => SectionGuard.Draw(worker, b2, target, ctx),
            style: style?.Merge(BaseStyle) ?? BaseStyle, id: worker.GetType().FullName);
    }
}
