using Providence.Components;
using Void;

namespace Providence;

/// <summary>
///     One piece of a declarative tab layout: a section, or something that arranges other nodes. Build a tree with
///     <see cref="LayoutBuilder" /> and return it from <see cref="ObjectLayout.Arrange" />.
///     <para>
///         A node is visible when a section under it applies to the object being edited. Invisible nodes are left out
///         altogether, headings and containers included, so a heading is never drawn over nothing.
///     </para>
///     <para>
///         Nodes are immutable and do not depend on the object, so build the tree once (a static field) rather than
///         every frame. A node belongs under one parent only.
///     </para>
/// </summary>
public abstract class LayoutNode
{
    /// <summary>Identifies the node among its siblings, so it keeps its state when a sibling before it drops out.</summary>
    internal string Id = "node";

    internal abstract bool Visible(LayoutScope scope);

    internal abstract void Render(UIBranch b, LayoutScope scope, LayoutState state);

    /// <summary>Adds the types of the sections and the ids of the slots this node places, for checking a layout.</summary>
    internal abstract void Collect(HashSet<Type> sections, HashSet<string> slots);
}

/// <summary>What one render of a layout tree needs to know across its nodes.</summary>
internal sealed class LayoutState
{
    /// <summary>Whether anything has been drawn yet; the first heading has no top margin.</summary>
    public bool Emitted;
}

internal sealed class SectionNode(Type type, Style? style) : LayoutNode
{
    internal override bool Visible(LayoutScope scope)
    {
        return scope.CanPlace(type);
    }

    internal override void Render(UIBranch b, LayoutScope scope, LayoutState state)
    {
        if (scope.Place(type, b, style)) state.Emitted = true;
    }

    internal override void Collect(HashSet<Type> sections, HashSet<string> slots)
    {
        sections.Add(type);
    }
}

/// <summary>
///     Where the sections that mods put in a <see cref="Slot" /> are drawn. With a style they share a container;
///     without, they go straight into the parent, one grid cell each.
/// </summary>
internal sealed class SlotNode(Slot slot, Style? style) : LayoutNode
{
    internal override bool Visible(LayoutScope scope)
    {
        return SlotHost.Has(slot.Id, scope.Target);
    }

    internal override void Render(UIBranch b, LayoutScope scope, LayoutState state)
    {
        if (!Visible(scope)) return;
        SlotHost.Draw(b, slot.Id, scope.Target, scope.Context, style);
        state.Emitted = true;
    }

    internal override void Collect(HashSet<Type> sections, HashSet<string> slots)
    {
        slots.Add(slot.Id);
    }
}

/// <summary>
///     Draws its children, optionally under a heading and inside a container. Without a style it is a fragment: the
///     heading and children become consecutive siblings in the parent, which is what a grid that flows heading and
///     section into columns needs.
/// </summary>
internal sealed class ContainerNode : LayoutNode
{
    private readonly LayoutNode[] _children;
    private readonly string? _heading;
    private readonly Style? _style;

    public ContainerNode(string? heading, Style? style, LayoutNode[] children)
    {
        _heading = heading;
        _style = style;
        _children = children;
        for (var i = 0; i < children.Length; i++) children[i].Id = "node" + i;
    }

    internal override bool Visible(LayoutScope scope)
    {
        foreach (var child in _children)
            if (child.Visible(scope))
                return true;
        return false;
    }

    internal override void Render(UIBranch b, LayoutScope scope, LayoutState state)
    {
        if (!Visible(scope)) return;

        if (_heading != null)
        {
            b.Heading(_heading, !state.Emitted);
            state.Emitted = true;
        }

        if (_style == null) RenderChildren(b, scope, state);
        else b.Div(b2 => RenderChildren(b2, scope, state), style: _style, id: Id);
    }

    private void RenderChildren(UIBranch b, LayoutScope scope, LayoutState state)
    {
        foreach (var child in _children) child.Render(b, scope, state);
    }

    internal override void Collect(HashSet<Type> sections, HashSet<string> slots)
    {
        foreach (var child in _children) child.Collect(sections, slots);
    }
}

/// <summary>
///     Builds a <see cref="LayoutNode" /> tree the way <see cref="UIBranch.Div" /> builds a UI one: nest builders, with
///     the style last. Nothing is drawn while building, so do it once (a static field) and return it from
///     <see cref="ObjectLayout.Arrange" />.
/// </summary>
/// <example>
///     <code>
///     static readonly LayoutNode General = LayoutBuilder.Build(b =>
///     {
///         b.Group("Basic", b2 =>
///         {
///             b2.Sec&lt;PawnSection_Name&gt;();
///             b2.Div(b3 => b3.Sec&lt;PawnSection_Age&gt;(), style: Column());
///         }, style: Grid());
///         b.Group&lt;PawnSection_Skills&gt;("Skills");
///     });
///     </code>
/// </example>
public sealed class LayoutBuilder
{
    private readonly List<LayoutNode> _nodes = [];

    private LayoutBuilder()
    {
    }

    /// <summary>The tree that <paramref name="builder" /> describes, its nodes placed one after the other.</summary>
    public static LayoutNode Build(Action<LayoutBuilder> builder)
    {
        return new ContainerNode(null, null, Collect(builder));
    }

    private static LayoutNode[] Collect(Action<LayoutBuilder> builder)
    {
        var b = new LayoutBuilder();
        builder(b);
        return [.. b._nodes];
    }

    /// <summary>
    ///     A section, drawn without a heading of its own; use <see cref="Group" /> to label it.
    /// </summary>
    /// <param name="style">Extra style for the section's own container.</param>
    public void Sec<TSection>(Style? style = null) where TSection : SectionWorker
    {
        _nodes.Add(new SectionNode(typeof(TSection), style));
    }

    /// <summary>
    ///     A container, drawn only when a section in it is visible. Without a style there is no container: the children
    ///     go straight into the parent.
    /// </summary>
    public void Div(Action<LayoutBuilder> builder, Style? style = null)
    {
        _nodes.Add(new ContainerNode(null, style, Collect(builder)));
    }

    /// <summary>
    ///     A heading over <paramref name="builder" />'s nodes, drawn only when a section in them is visible. With a style
    ///     they share a container; without, the heading and nodes go straight into the parent, which is what a grid that
    ///     flows a heading over its section down each column needs.
    /// </summary>
    public void Group(string heading, Action<LayoutBuilder> builder, Style? style = null)
    {
        _nodes.Add(new ContainerNode(heading, style, Collect(builder)));
    }

    /// <summary>
    ///     Where the sections that mods put in <paramref name="slot" /> are drawn; nothing if there are none for this
    ///     object. Without a style they go straight into the parent, so in a grid each is a cell.
    /// </summary>
    public void Slot(Slot slot, Style? style = null)
    {
        _nodes.Add(new SlotNode(slot, style));
    }

    /// <summary>A heading over a single section, drawn only when the section is visible.</summary>
    /// <param name="style">Extra style for the section's own container.</param>
    public void Group<TSection>(string heading, Style? style = null) where TSection : SectionWorker
    {
        _nodes.Add(new ContainerNode(heading, null, [new SectionNode(typeof(TSection), style)]));
    }
}
