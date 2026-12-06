using System.Runtime.CompilerServices;
using Void;

namespace Providence;

/// <summary>
///     One part of the description of a tab's layout: a section, a slot, or a container of more. A description is built
///     once, when the tab is first used, and walked every frame, so a tab can say which sections it holds without
///     drawing them.
/// </summary>
public abstract class LayoutNode
{
    internal abstract void Draw(LayoutBranch b);

    /// <summary>Whether a section or slot of this node applies to <paramref name="target" />.</summary>
    internal abstract bool Applies(object target);

    /// <summary>
    ///     Adds the sections of this node that apply to <paramref name="target" />, for tests; those in slots are not
    ///     added. Nothing is drawn from this list.
    /// </summary>
    internal virtual void Collect(object target, List<SectionWorker> into)
    {
    }
}

/// <summary>
///     A node holding more nodes, and how they are added: the same calls a <see cref="LayoutBranch" /> has, but they
///     only describe. The root of a layout is one of these.
/// </summary>
/// <example>
///     <code>
///     b.Group("Basic", b2 =>
///     {
///         b2.Section&lt;PawnSection_Name&gt;();
///         b2.Region(b3 => b3.Section&lt;PawnSection_Age&gt;(), ColumnStyle);
///     }, GridStyle);
///     </code>
/// </example>
public class LayoutContainer : LayoutNode
{
    private readonly List<LayoutNode> _children = [];

    // One delegate for the life of the node, not one per frame.
    private readonly Action<LayoutBranch> _drawChildren;

    private LayoutContainer()
    {
        _drawChildren = DrawChildren;
    }

    internal static LayoutContainer Build(Action<LayoutContainer> describe)
    {
        var root = new LayoutContainer();
        describe(root);
        return root;
    }

    /// <summary>A section, if it applies to the object. It has no heading of its own.</summary>
    /// <param name="style">Extra style for the section's own container.</param>
    public void Section<TSection>(Style? style = null) where TSection : SectionWorker
    {
        _children.Add(new SectionNode<TSection>(style));
    }

    /// <summary>Where the sections that mods attach to <paramref name="slot" /> are drawn.</summary>
    public void Slot(Slot slot, Style? style = null)
    {
        _children.Add(new SlotNode(slot, style));
    }

    /// <summary>A container, hidden when nothing in it applies to the object.</summary>
    public void Region(Action<LayoutContainer> describe, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var node = new RegionNode(style, file, line);
        describe(node);
        _children.Add(node);
    }

    /// <summary>A heading over what <paramref name="describe" /> adds, both hidden when nothing of that applies.</summary>
    public void Group(string heading, Action<LayoutContainer> describe, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var node = new GroupNode(heading, style, file, line);
        describe(node);
        _children.Add(node);
    }

    /// <summary>A heading over a single section, hidden with it.</summary>
    public void Group<TSection>(string heading, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0) where TSection : SectionWorker
    {
        Group(heading, g => g.Section<TSection>(style), null, file, line);
    }

    /// <summary>Draws the layout, as the root, for <paramref name="target" />.</summary>
    internal void DrawRoot(UIBranch b, object target, IEditorContext ctx)
    {
        DrawChildren(LayoutBranch.Root(b, new LayoutScope(target, ctx)));
    }

    internal override void Draw(LayoutBranch b)
    {
        DrawChildren(b);
    }

    private void DrawChildren(LayoutBranch b)
    {
        foreach (var child in _children) child.Draw(b);
    }

    internal override bool Applies(object target)
    {
        foreach (var child in _children)
            if (child.Applies(target))
                return true;
        return false;
    }

    internal override void Collect(object target, List<SectionWorker> into)
    {
        foreach (var child in _children) child.Collect(target, into);
    }

    private sealed class SectionNode<TSection>(Style? style) : LayoutNode where TSection : SectionWorker
    {
        internal override void Draw(LayoutBranch b)
        {
            b.Section<TSection>(style);
        }

        internal override bool Applies(object target)
        {
            return SectionWorker.Of<TSection>() is { } w && SectionGuard.Show(w, target);
        }

        internal override void Collect(object target, List<SectionWorker> into)
        {
            if (SectionWorker.Of<TSection>() is { } w && SectionGuard.Show(w, target)) into.Add(w);
        }
    }

    private sealed class SlotNode(Slot slot, Style? style) : LayoutNode
    {
        internal override void Draw(LayoutBranch b)
        {
            b.Slot(slot, style);
        }

        internal override bool Applies(object target)
        {
            return SlotHost.Has(slot.Id, target);
        }
    }

    private sealed class RegionNode(Style? style, string? file, int line) : LayoutContainer
    {
        internal override void Draw(LayoutBranch b)
        {
            b.Region(_drawChildren, style, file, line);
        }
    }

    private sealed class GroupNode(string heading, Style? style, string? file, int line) : LayoutContainer
    {
        internal override void Draw(LayoutBranch b)
        {
            b.Group(heading, _drawChildren, style, file, line);
        }
    }
}
