using Providence.Components;
using Verse;
using Void;
using static Void.Styles;

namespace Providence;

/// <summary>
///     How the sections of one tab (a <see cref="SectionCategory" />) are arranged. The base class stacks them one under
///     the other, each under its label, which is what every object without a layout of its own gets.
///     <para>
///         Subclass <see cref="ObjectLayout{T}" /> to arrange the sections of a type by hand. Layouts are found by
///         reflection, like sections; the first one that applies to the object is used.
///     </para>
///     <para>
///         Sections added by mods are not arranged: they go into the <see cref="Slot" />s the layout hosts (a slot node
///         in the tree, or <see cref="SlotHost.Draw{T}" /> in code), and the rest below everything else, in the tab's
///         bottom slot. That one is drawn for every layout, so a mod's section always shows up.
///     </para>
/// </summary>
public class ObjectLayout
{
    private static readonly ObjectLayout Default = new();
    private static List<ObjectLayout>? _all;

    private static List<ObjectLayout> All => _all ??=
    [
        .. typeof(ObjectLayout)
            .AllSubclassesNonAbstract()
            .Select(t => (ObjectLayout)Activator.CreateInstance(t)!)
    ];

    public static ObjectLayout For(object obj)
    {
        return All.FirstOrDefault(l => l.AppliesTo(obj)) ?? Default;
    }

    public virtual bool AppliesTo(object obj)
    {
        return true;
    }

    /// <summary>
    ///     Describes one tab as a tree (see <see cref="LayoutBuilder" />), or returns null to stack its sections in order.
    ///     Headings and containers with nothing visible under them are left out. Return a tree built once, not one
    ///     built per call.
    /// </summary>
    public virtual LayoutNode? Arrange(SectionCategory category, object target)
    {
        return null;
    }

    /// <summary>Draws one tab: its layout, then the bottom slot for the sections of mods.</summary>
    public void DrawCategory(UIBranch b, LayoutScope scope)
    {
        DrawBody(b, scope);
        SlotHost.DrawBottom(b, scope);
    }

    /// <summary>
    ///     Draws the tab's own sections: the tree from <see cref="Arrange" />, or all of them stacked when there is none.
    ///     <para>
    ///         Override to draw by hand instead, placing sections with <see cref="LayoutScope.Section{TSection}" />. Check
    ///         <see cref="LayoutScope.Has{TSection}" /> before drawing a heading, or it shows over nothing.
    ///     </para>
    /// </summary>
    protected virtual void DrawBody(UIBranch b, LayoutScope scope)
    {
        var root = Arrange(scope.Category, scope.Target);
        if (root != null) scope.Draw(b, root);
        else scope.DrawStacked(b);
    }
}

/// <summary>An <see cref="ObjectLayout" /> for one type of object.</summary>
public abstract class ObjectLayout<T> : ObjectLayout where T : class
{
    public sealed override bool AppliesTo(object obj)
    {
        return obj is T;
    }

    public sealed override LayoutNode? Arrange(SectionCategory category, object target)
    {
        return Arrange(category, (T)target);
    }

    /// <summary>
    ///     Describes one tab of <paramref name="target" /> as a tree, or returns null for the tabs that are just stacked.
    /// </summary>
    protected virtual LayoutNode? Arrange(SectionCategory category, T target)
    {
        return null;
    }
}

/// <summary>
///     What a layout draws one tab with: the sections that belong to it, and what they are drawn for.
/// </summary>
public sealed class LayoutScope(object target, IEditorContext context, SectionCategory category,
    IReadOnlyList<SectionWorker> sections)
{
    private static readonly Style BaseStyle = Column(GenUI.GapTiny);

    public object Target { get; } = target;
    public IEditorContext Context { get; } = context;
    public SectionCategory Category { get; } = category;

    /// <summary>
    ///     Draws <typeparamref name="TSection" />, if it belongs to this tab and applies to the target. Returns whether it
    ///     was drawn. It has no heading: put one over it where the layout wants one (<see cref="LayoutBuilder.Group" />).
    /// </summary>
    public bool Section<TSection>(UIBranch b, Style? style = null) where TSection : SectionWorker
    {
        return Place(typeof(TSection), b, style);
    }

    /// <summary>
    ///     Whether <typeparamref name="TSection" /> is in this tab for the target, so a layout drawn by hand can leave out
    ///     the heading of one that is not.
    /// </summary>
    public bool Has<TSection>() where TSection : SectionWorker
    {
        return sections.Any(s => s is TSection);
    }

    /// <summary>Draws a layout tree. Nodes with no visible section under them are left out.</summary>
    public void Draw(UIBranch b, LayoutNode root)
    {
        root.Render(b, this, new LayoutState());
    }

    /// <summary>Whether a section of this type is in the tab.</summary>
    internal bool CanPlace(Type type)
    {
        return sections.Any(type.IsInstanceOfType);
    }

    internal bool Place(Type type, UIBranch b, Style? style)
    {
        var worker = sections.FirstOrDefault(type.IsInstanceOfType);
        if (worker == null)
        {
            // Easy to miss otherwise: the section is there, but in another tab, so this layout can never place it.
            if (SectionWorker.All.Any(s => type.IsInstanceOfType(s) && s.ShowFor(Target) && s.Category != Category))
                Log.WarningOnce(
                    $"[Providence] {type.Name} is not in the {Category.Label} category, so it cannot be placed there.",
                    type.GetHashCode() ^ Category.GetHashCode());
            return false;
        }

        DrawWorker(b, worker, Target, Context, false, false, style);
        return true;
    }

    /// <summary>
    ///     Draws every section of the tab (those of mods excepted, they have their slots), stacked in order, each under
    ///     its label: what an object without a layout gets.
    /// </summary>
    internal void DrawStacked(UIBranch b)
    {
        var first = true;
        foreach (var worker in sections)
        {
            if (worker is ModSectionWorker) continue;
            DrawWorker(b, worker, Target, Context, true, first, null);
            first = false;
        }
    }

    internal static void DrawWorker(UIBranch b, SectionWorker worker, object target, IEditorContext ctx, bool heading,
        bool first, Style? style)
    {
        // Component state is keyed by call site, and sections that share a base class share their call sites (the style
        // item tables, the thing tables). Each section gets a node of its own to keep them apart: two of them in one
        // parent would otherwise share a table's state, even of another row type.
        b.Div(b2 =>
        {
            if (heading) b2.Heading(worker.Label, first);
            SectionGuard.Draw(worker, b2, target, ctx);
        }, style: style?.Merge(BaseStyle) ?? BaseStyle, id: worker.GetType().FullName);
    }
}
