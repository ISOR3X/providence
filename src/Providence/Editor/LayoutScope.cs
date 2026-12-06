using Verse;
using Providence.Components;
using Void;
using static Void.Styles;

namespace Providence;

/// <summary>
///     What a layout draws one tab with: the sections that belong to it, and what they are drawn for.
/// </summary>
public sealed class LayoutScope(object target, IEditorContext context, string tabId,
    IReadOnlyList<SectionWorker> sections)
{
    private static readonly Style BaseStyle = Column(GenUI.GapTiny);

    public object Target { get; } = target;
    public IEditorContext Context { get; } = context;

    /// <summary>The id of the <see cref="TabWorker" /> this is for; its bottom slot is drawn after the layout.</summary>
    public string TabId { get; } = tabId;

    /// <summary>
    ///     Draws <typeparamref name="TSection" />, if it is in the tab and applies to the target. Returns whether it was
    ///     drawn. It has no heading: put one over it where the layout wants one (<c>Group</c> of
    ///     <see cref="LayoutBranch" />).
    /// </summary>
    internal bool Section<TSection>(UIBranch b, Style? style = null) where TSection : SectionWorker
    {
        var worker = sections.FirstOrDefault(s => s is TSection);
        if (worker == null) return false;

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
