using Void;

namespace Providence;

/// <summary>
///     A section of the editor: a piece of UI for editing one thing of an object. It does not know where it is shown:
///     a <see cref="TabWorker" /> places it, or it attaches itself to a slot (<see cref="SlottedSectionWorker{T}" />).
/// </summary>
public abstract class SectionWorker(string label)
{
    // What SectionGuard keeps of this section's failures; plain fields, as they are read for every section every frame.
    internal bool DrawDisabled;
    internal int DrawFailures;
    internal bool ShowDisabled;
    internal int ShowFailures;

    /// <summary>
    ///     Every concrete SectionWorker, instantiated once on first use. One that cannot be created (a compat section
    ///     for a mod that changed, say) is logged with the mod it is from and left out, not allowed to take the others
    ///     with it.
    /// </summary>
    public static IReadOnlyList<SectionWorker> All => ExtensionPoint<SectionWorker>.All;

    public string Label { get; } = label;

    /// <summary>The section of type <typeparamref name="TSection" />, or null when it could not be created.</summary>
    internal static SectionWorker? Of<TSection>() where TSection : SectionWorker
    {
        return Holder<TSection>.Worker;
    }

    public static IEnumerable<SectionWorker> For(object obj)
    {
        return All.Where(w => SectionGuard.Show(w, obj));
    }

    public abstract bool ShowFor(object obj);
    public abstract void DrawSectionContents(UIBranch b, object obj, IEditorContext ctx);

    // Looked up once for each type.
    private static class Holder<TSection> where TSection : SectionWorker
    {
        internal static readonly SectionWorker? Worker = All.OfType<TSection>().FirstOrDefault();
    }
}

public abstract class SectionWorker<T>(string label) : SectionWorker(label) where T : class
{
    public override bool ShowFor(object obj)
    {
        return obj is T;
    }

    public override void DrawSectionContents(UIBranch b, object obj, IEditorContext ctx)
    {
        DrawSectionContents(b, (T)obj, ctx);
    }

    protected abstract void DrawSectionContents(UIBranch b, T t, IEditorContext ctx);
}

/// <summary>
///     A section that is not placed by a layout, but attaches itself to a <see cref="Slot" />, typically one of a tab
///     (<see cref="TabWorker.Bottom" /> if it needs no particular place). It draws its own heading, if it wants one,
///     and can give itself a <see cref="Style" /> for the slot to fit it in. Several can attach to one slot: they are
///     drawn by <see cref="Order" />, then by type name.
/// </summary>
public abstract class SlottedSectionWorker(string label) : SectionWorker(label)
{
    /// <summary>The id of the slot the section is drawn in.</summary>
    internal abstract string SlotId { get; }

    /// <summary>Where the section comes in its slot, lowest first. The convention is steps of 10.</summary>
    public virtual int Order => 0;

    /// <summary>Style of the section's own container, to fit the slot it is in (spanning grid columns, say).</summary>
    public virtual Style? Style => null;
}

/// <summary>A <see cref="SlottedSectionWorker" /> for <typeparamref name="T" />s.</summary>
public abstract class SlottedSectionWorker<T>(string label) : SlottedSectionWorker(label) where T : class
{
    /// <summary>The slot the section is drawn in; a static field of whoever declared it, so a typo does not compile.</summary>
    protected abstract Slot AttachTo { get; }

    internal override string SlotId => AttachTo.Id;

    public override bool ShowFor(object obj)
    {
        return obj is T;
    }

    public override void DrawSectionContents(UIBranch b, object obj, IEditorContext ctx)
    {
        DrawSectionContents(b, (T)obj, ctx);
    }

    protected abstract void DrawSectionContents(UIBranch b, T t, IEditorContext ctx);
}

/// <summary>
///     A section whose content is a layout of other sections: how a mod arranges several of its own (a heading over
///     two of them in a grid, say) without a tab of its own. It attaches to a slot like any slotted section, and is
///     shown when something in its layout applies, so the heading goes with them. The sections it places are plain
///     <see cref="SectionWorker{T}" />s, drawn nowhere else; the shared styles are in <see cref="LayoutStyles" />.
/// </summary>
/// <example>
///     <code>
///     protected override void Describe(LayoutContainer b)
///     {
///         b.Group("Empire", b2 =>
///         {
///             b2.Section&lt;PawnSection_Vassals&gt;();
///             b2.Section&lt;PawnSection_Honors&gt;();
///         }, LayoutStyles.TwoColumns);
///     }
///     </code>
/// </example>
public abstract class SlottedLayoutWorker<T>(string label) : SlottedSectionWorker<T>(label) where T : class
{
    private LayoutContainer? _layout;

    private LayoutContainer Layout => _layout ??= LayoutContainer.Build(Describe);

    /// <summary>Describes the layout. Called once, so what is added here is the same for every object.</summary>
    protected abstract void Describe(LayoutContainer b);

    public override bool ShowFor(object obj)
    {
        return obj is T && Layout.Applies(obj);
    }

    protected override void DrawSectionContents(UIBranch b, T t, IEditorContext ctx)
    {
        Layout.DrawRoot(b, t, ctx);
    }
}
