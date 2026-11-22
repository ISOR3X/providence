using Providence.Components;
using Verse;
using Void;
using static Void.Styles;

namespace Providence;

/// <summary>
///     How the sections of one tab (a <see cref="SectionCategory" />) are arranged. The base class stacks them one under
///     the other, which is what every object without a layout of its own gets.
///     <para>
///         Subclass <see cref="ObjectLayout{T}" /> to arrange the sections of a type by hand. Layouts are found by
///         reflection, like sections; the first one that applies to the object is used.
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

    /// <summary>
    ///     Draws one tab: the tree from <see cref="Arrange" />, then <see cref="LayoutScope.DrawUnplaced" /> so a section
    ///     nobody placed (one added by a mod, say) still shows up, under the others.
    ///     <para>
    ///         Override to draw by hand instead, placing sections with <see cref="LayoutScope.Section{TSection}" />. Check
    ///         <see cref="LayoutScope.Has{TSection}" /> before drawing a heading, or it shows over nothing.
    ///     </para>
    /// </summary>
    public virtual void DrawCategory(UIBranch b, LayoutScope scope)
    {
        var root = Arrange(scope.Category, scope.Target);
        if (root != null) scope.Draw(b, root);
        scope.DrawUnplaced(b);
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
///     What a layout draws one tab with: the sections that belong to it, and a record of which of them it has placed.
/// </summary>
public sealed class LayoutScope(object target, IEditorContext context, SectionCategory category,
    IReadOnlyList<SectionWorker> sections)
{
    private readonly HashSet<SectionWorker> _placed = [];

    public object Target { get; } = target;
    public IEditorContext Context { get; } = context;
    public SectionCategory Category { get; } = category;

    /// <summary>
    ///     Draws <typeparamref name="TSection" />, if it belongs to this tab and applies to the target. Returns whether it
    ///     was drawn. A section is only drawn once, however often it is placed.
    /// </summary>
    /// <param name="heading">Whether the section's label is drawn over it; leave it off where the layout labels it.</param>
    public bool Section<TSection>(UIBranch b, bool heading = true, Style? style = null) where TSection : SectionWorker
    {
        return Place(typeof(TSection), b, heading, style);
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

    /// <summary>Whether a section of this type is in the tab and has not been drawn yet.</summary>
    internal bool CanPlace(Type type)
    {
        var worker = sections.FirstOrDefault(type.IsInstanceOfType);
        return worker != null && !_placed.Contains(worker);
    }

    internal bool Place(Type type, UIBranch b, bool heading, Style? style)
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

        if (!_placed.Add(worker)) return false;
        Draw(b, worker, heading, true, style);
        return true;
    }

    /// <summary>
    ///     Draws every section of the tab that has not been placed, stacked in order. The headings are always drawn, since
    ///     nothing else says what a section is.
    /// </summary>
    public void DrawUnplaced(UIBranch b)
    {
        // Under something placed by hand, the first heading wants the gap that a heading at the top does not.
        var first = _placed.Count == 0;
        foreach (var worker in sections)
        {
            if (!_placed.Add(worker)) continue;
            Draw(b, worker, true, first);
            first = false;
        }
    }

    private static Style BaseStyle = Column(GenUI.GapTiny);

    private void Draw(UIBranch b, SectionWorker worker, bool heading, bool first, Style?  style = null)
    {
        // Component state is keyed by call site, and sections that share a base class share their call sites (the style
        // item tables, the thing tables). Each section gets a node of its own to keep them apart: two of them in one
        // parent would otherwise share a table's state, even of another row type.
        b.Div(b2 =>
        {
            if (heading) b2.Heading(worker.Label, first);
            worker.DrawSectionContents(b2, Target, Context);
        }, style: style?.Merge(BaseStyle) ?? BaseStyle, id: worker.GetType().FullName);
    }
}
