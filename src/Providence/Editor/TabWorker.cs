using Void;

namespace Providence;

/// <summary>
///     A tab of the editor, for the objects it <see cref="AppliesTo" />. It is the one place that says which sections
///     are in the tab and how they are arranged: a section does not know its tab. Tabs are found by reflection, like
///     sections. A tab is shown when something in it applies to the object, so a tab of traits and the like stays out
///     of an animal's editor without a check for it.
///     <para>
///         The layout is described once (see <see cref="TabWorker{T}.Describe" />) and drawn from that description.
///         Mods put sections in a tab by attaching a <see cref="SlottedSectionWorker{T}" /> to a slot of it; the
///         tab's <see cref="Bottom" /> slot takes those that need no particular place.
///     </para>
/// </summary>
public abstract class TabWorker
{
    private LayoutContainer? _layout;

    private protected TabWorker(string id, string label, int priority, Slot bottom)
    {
        Id = id;
        Label = label;
        Priority = priority;
        Bottom = bottom;
    }

    /// <summary>Every tab, in no particular order.</summary>
    public static IReadOnlyList<TabWorker> All => ExtensionPoint<TabWorker>.All;

    /// <summary>The tab of type <typeparamref name="TTab" />, for a mod to name its slots by.</summary>
    public static TTab Of<TTab>() where TTab : TabWorker
    {
        return All.OfType<TTab>().First();
    }

    public string Id { get; }
    public string Label { get; }

    /// <summary>Where the tab comes among the others, lowest first.</summary>
    public int Priority { get; }

    /// <summary>
    ///     The slot at the bottom of the tab, which every tab has, for sections that need no particular place. It is
    ///     drawn for every layout, so a section attached to it always shows up.
    /// </summary>
    public Slot Bottom { get; }

    public abstract bool AppliesTo(object target);

    private protected abstract void DescribeLayout(LayoutContainer root);

    private LayoutContainer Layout => _layout ??= LayoutContainer.Build(DescribeLayout);

    /// <summary>Whether the tab has anything to show for <paramref name="target" />.</summary>
    internal bool IsVisible(object target)
    {
        var contents = new TabContents();
        Layout.Collect(target, contents);
        if (contents.Sections.Count > 0) return true;
        foreach (var slot in contents.Slots)
            if (SlotHost.Has(slot, target))
                return true;
        return SlotHost.Has(Bottom.Id, target);
    }

    /// <summary>The sections of the tab that apply to <paramref name="target" />, as its layout holds them.</summary>
    internal List<SectionWorker> SectionsFor(object target)
    {
        var contents = new TabContents();
        Layout.Collect(target, contents);
        return contents.Sections;
    }

    internal void Draw(UIBranch b, object target, IEditorContext ctx)
    {
        var contents = new TabContents();
        Layout.Collect(target, contents);
        var scope = new LayoutScope(target, ctx, Id, contents.Sections);
        Layout.Draw(LayoutBranch.Root(b, scope));
        SlotHost.Draw(b, Bottom.Id, target, ctx, null);
    }
}

/// <summary>An <see cref="TabWorker" /> for one type of object.</summary>
public abstract class TabWorker<T>(string id, string label, int priority = 0)
    : TabWorker(id, label, priority, new Slot<T>("bottom:" + id)) where T : class
{
    public override bool AppliesTo(object target)
    {
        return target is T;
    }

    private protected sealed override void DescribeLayout(LayoutContainer root)
    {
        Describe(root);
    }

    /// <summary>
    ///     Describes the layout. Called once, so what is added here is the same for every object.
    /// </summary>
    protected abstract void Describe(LayoutContainer b);
}
