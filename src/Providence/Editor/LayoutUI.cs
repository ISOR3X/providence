using System.Runtime.CompilerServices;
using Providence.Components;
using Void;
using Void.Native;

namespace Providence;

/// <summary>
///     Prototype: layouts written directly on <see cref="UIBranch" />, instead of as a <see cref="LayoutNode" /> tree.
///     Everything is added as it comes and what turns out to hold no section is hidden afterwards, which a node's style
///     allows until the build is over.
///     <para>
///         Only <c>Region</c> and <c>Group</c> hide themselves. A bare <c>Div</c> in a layout stays, and takes up a
///         gap when empty.
///     </para>
/// </summary>
public static class LayoutUI
{
    /// <summary>Starts a layout: the other methods here only work inside <paramref name="builder" />.</summary>
    public static void Layout(this UIBranch b, LayoutScope scope, Action<UIBranch> builder)
    {
        b.Provide(new LayoutPass(scope), builder);
    }

    /// <summary>A section, if it is in the tab and applies to the object. It has no heading of its own.</summary>
    public static void Section<TSection>(this UIBranch b, Style? style = null) where TSection : SectionWorker
    {
        var pass = b.Inject<LayoutPass>();
        if (pass.Scope.Section<TSection>(b, style)) pass.Placed++;
    }

    /// <summary>The sections mods put in <paramref name="slot" />.</summary>
    public static void Slot(this UIBranch b, Slot slot, Style? style = null)
    {
        var pass = b.Inject<LayoutPass>();
        if (!SlotHost.Has(slot.Id, pass.Scope.Target)) return;
        SlotHost.Draw(b, slot.Id, pass.Scope.Target, pass.Scope.Context, style);
        pass.Placed++;
    }

    /// <summary>A container, hidden when nothing was placed in it.</summary>
    public static void Region(this UIBranch b, Action<UIBranch> builder, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var pass = b.Inject<LayoutPass>();
        var before = pass.Placed;
        var node = b.Div(builder, style: style, file: file, line: line);
        if (pass.Placed == before) node.Display(TaffyDisplay.None);
    }

    /// <summary>
    ///     A heading over what <paramref name="builder" /> places, both hidden when that is nothing. With a style the
    ///     sections share a container; without, the heading and sections go straight into the parent.
    /// </summary>
    public static void Group(this UIBranch b, string heading, Action<UIBranch> builder, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var pass = b.Inject<LayoutPass>();
        var before = pass.Placed;
        var node = b.HeadingNode(heading, before == 0, file, line);
        if (style == null) builder(b);
        else b.Region(builder, style, file, line);
        if (pass.Placed == before) node.Display(TaffyDisplay.None);
    }

    /// <summary>A heading over a single section.</summary>
    public static void Group<TSection>(this UIBranch b, string heading,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0) where TSection : SectionWorker
    {
        b.Group(heading, static b2 => b2.Section<TSection>(), null, file, line);
    }

    /// <summary>What one run of a layout keeps: the tab it is for, and how many sections were placed so far.</summary>
    private sealed class LayoutPass(LayoutScope scope)
    {
        public readonly LayoutScope Scope = scope;
        public int Placed;
    }
}
