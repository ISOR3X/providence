using System.Runtime.CompilerServices;
using Providence.Components;
using Void;
using Void.Native;

namespace Providence;

/// <summary>
///     What layouts are written with: a <see cref="UIBranch" /> that can also place sections. It is a type of its own,
///     so that only a layout can call these, and anything else drawn by one goes through <see cref="Ui" />.
///     <para>
///         A heading or container is only shown when a section under it applies to the object, so an animal does not get
///         the labels of traits and the like: everything is added as it comes, and what turns out to hold no section is
///         hidden afterwards. Only <c>Region</c> and <c>Group</c> hide themselves. A bare <c>Div</c> on
///         <see cref="Ui" /> stays, takes up a gap when empty, and cannot have sections placed in it.
///     </para>
/// </summary>
/// <example>
///     <code>
///     b.Group("Basic", b2 =>
///     {
///         b2.Section&lt;PawnSection_Name&gt;();
///         b2.Region(b3 => b3.Section&lt;PawnSection_Age&gt;(), ColumnStyle);
///     }, GridStyle);
///     b.Group&lt;PawnSection_Skills&gt;("Skills");
///     </code>
/// </example>
public readonly ref struct LayoutBranch
{
    private readonly LayoutPass _pass;

    private LayoutBranch(UIBranch ui, LayoutPass pass)
    {
        Ui = ui;
        _pass = pass;
    }

    /// <summary>The branch of the tree this one adds to, for what is not a section: text, buttons, custom drawing.</summary>
    public UIBranch Ui { get; }

    /// <summary>The start of a layout of the tab <paramref name="scope" /> is for, in <paramref name="ui" />.</summary>
    internal static LayoutBranch Root(UIBranch ui, LayoutScope scope)
    {
        return new LayoutBranch(ui, new LayoutPass(scope));
    }

    /// <summary>
    ///     A section, if it is in the tab and applies to the object. It has no heading of its own; use <c>Group</c> to
    ///     label it.
    /// </summary>
    /// <param name="style">Extra style for the section's own container.</param>
    public void Section<TSection>(Style? style = null) where TSection : SectionWorker
    {
        if (_pass.Scope.Section<TSection>(Ui, style)) _pass.Placed++;
    }

    /// <summary>
    ///     Where the sections that mods put in <paramref name="slot" /> are drawn; nothing if there are none for this
    ///     object. Without a style they go straight into the parent, so in a grid each is a cell.
    /// </summary>
    public void Slot(Slot slot, Style? style = null)
    {
        if (!SlotHost.Has(slot.Id, _pass.Scope.Target)) return;
        SlotHost.Draw(Ui, slot.Id, _pass.Scope.Target, _pass.Scope.Context, style);
        _pass.Placed++;
    }

    /// <summary>A container, hidden when nothing was placed in it.</summary>
    public void Region(Action<LayoutBranch> builder, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var pass = _pass;
        var before = pass.Placed;
        var node = Ui.Div(ui => builder(new LayoutBranch(ui, pass)), style: style, file: file, line: line);
        if (pass.Placed == before) node.Display(TaffyDisplay.None);
    }

    /// <summary>
    ///     A heading over what <paramref name="builder" /> places, both hidden when that is nothing. With a style the
    ///     sections share a container; without, the heading and sections go straight into the parent, which is what a
    ///     grid that flows a heading over its section down each column needs.
    /// </summary>
    public void Group(string heading, Action<LayoutBranch> builder, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var before = _pass.Placed;
        // The first heading shown has no top margin.
        var node = Ui.HeadingNode(heading, before == 0, file, line);
        if (style == null) builder(this);
        else Region(builder, style, file, line);
        if (_pass.Placed == before) node.Display(TaffyDisplay.None);
    }

    /// <summary>A heading over a single section, hidden with it.</summary>
    /// <param name="style">Extra style for the section's own container.</param>
    public void Group<TSection>(string heading, Style? style = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0) where TSection : SectionWorker
    {
        Group(heading, b => b.Section<TSection>(style), null, file, line);
    }

    /// <summary>What one run of a layout keeps: the tab it is for, and how many sections were placed so far.</summary>
    private sealed class LayoutPass(LayoutScope scope)
    {
        public readonly LayoutScope Scope = scope;
        public int Placed;
    }
}
