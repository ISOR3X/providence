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

    /// <summary>Adds the sections of this node that apply to <paramref name="target" />, and the slots it hosts.</summary>
    internal abstract void Collect(object target, TabContents into);
}

/// <summary>What a tab holds for one object.</summary>
internal sealed class TabContents
{
    public readonly List<SectionWorker> Sections = [];
    public readonly List<string> Slots = [];
}

/// <summary>
///     A node holding more nodes, and how they are added: the same calls a <see cref="LayoutBranch" /> has, but they
///     only describe. The root of a tab's layout is one of these.
/// </summary>
/// <example>
///     <code>
///     b.Group("Basic", b2 =>
///     {
///         b2.Section&lt;PawnSection_Name&gt;();
///         b2.Region(b3 => b3.Section&lt;PawnSection_Age&gt;(), ColumnStyle);
///     }, GridStyle);///     </code>
/// </example>
public class LayoutContainer : LayoutNode
{
    private readonly List<LayoutNode> _children = [];
    private readonly Action<LayoutBranch> _drawChildren;

    internal LayoutContainer()
    {
        _drawChildren = DrawChildren;
    }

    internal Action<LayoutBranch> DrawChildrenAction => _drawChildren;

    internal static LayoutContainer Build(Action<LayoutContainer> describe)
    {
        var root = new LayoutContainer();
        describe(root);
        return root;
    }

    /// <summary>A section, if it is in the tab and applies to the object. It has no heading of its own.</summary>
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

    /// <summary>A container, hidden when nothing was placed in it.</summary>
    public void Region(Action<LayoutContainer> describe, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var node = new RegionNode(style, file, line);
        describe(node);
        _children.Add(node);
    }

    /// <summary>A heading over what <paramref name="describe" /> adds, both hidden when that places nothing.</summary>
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

    internal override void Draw(LayoutBranch b)
    {
        DrawChildren(b);
    }

    internal void DrawChildren(LayoutBranch b)
    {
        foreach (var child in _children) child.Draw(b);
    }

    internal override void Collect(object target, TabContents into)
    {
        foreach (var child in _children) child.Collect(target, into);
    }

    private sealed class SectionNode<TSection>(Style? style) : LayoutNode where TSection : SectionWorker
    {
        private SectionWorker? _worker;

        internal override void Draw(LayoutBranch b)
        {
            b.Section<TSection>(style);
        }

        internal override void Collect(object target, TabContents into)
        {
            _worker ??= SectionWorker.All.FirstOrDefault(w => w is TSection);
            if (_worker != null && SectionGuard.Show(_worker, target)) into.Sections.Add(_worker);
        }
    }

    private sealed class SlotNode(Slot slot, Style? style) : LayoutNode
    {
        internal override void Draw(LayoutBranch b)
        {
            b.Slot(slot, style);
        }

        internal override void Collect(object target, TabContents into)
        {
            into.Slots.Add(slot.Id);
        }
    }

    private sealed class RegionNode(Style? style, string? file, int line) : LayoutContainer
    {
        internal override void Draw(LayoutBranch b)
        {
            b.Region(DrawChildrenAction, style, file, line);
        }
    }

    private sealed class GroupNode(string heading, Style? style, string? file, int line) : LayoutContainer
    {
        internal override void Draw(LayoutBranch b)
        {
            b.Group(heading, DrawChildrenAction, style, file, line);
        }
    }

}
