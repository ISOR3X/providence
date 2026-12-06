using Void;

namespace Providence;

/// <summary>
///     A tab of the editor, for the objects it <see cref="AppliesTo" />. It is the one place that says which sections
///     are in the tab and how they are arranged: a section does not know its tab. Tabs are found by reflection, like
///     sections. A tab is shown when something in it applies to the object, so a tab of traits and the like stays out
///     of an animal's editor without a check for it.
///     <para>
///         The layout is described once (see <see cref="Describe" />) and drawn from that description. Mods put
///         sections in a tab by attaching a <see cref="SlottedSectionWorker{T}" /> to a slot of it; the tab's
///         <see cref="Bottom" /> slot takes those that need no particular place.
///     </para>
/// </summary>
public abstract class TabWorker
{
    private static TabWorker[]? _byPriority;

    // The slot is made here, not by the caller, because its id is by the type of the tab, which is not known to a
    // constructor's arguments.
    private protected TabWorker(string id, string label, int priority, Func<string, Slot> makeBottom)
    {
        Id = id;
        Label = label;
        Priority = priority;
        // By type and not by id: the tabs of other objects are "general" too.
        Bottom = makeBottom("bottom:" + GetType().FullName);
    }

    /// <summary>Every tab, in no particular order.</summary>
    public static IReadOnlyList<TabWorker> All => ExtensionPoint<TabWorker>.All;

    /// <summary>
    ///     Names the tab among those of other kinds of object (every kind has a "general" one), and is what the editor
    ///     remembers the open tab by. Same id's across tab workers for different objects mean switching objects opens the tab
    ///     with the same id.
    /// </summary>
    public string Id { get; }

    public string Label { get; }

    /// <summary>Where the tab comes among the others, lowest first.</summary>
    private int Priority { get; }

    /// <summary>
    ///     The slot at the bottom of the tab, which every tab has, for sections that need no particular place. It is
    ///     drawn for every layout, so a section attached to it always shows up.
    /// </summary>
    public Slot Bottom { get; }

    private LayoutContainer Layout => field ??= LayoutContainer.Build(Describe);

    /// <summary>The tab of type <typeparamref name="TTab" />, for a mod to name its slots by.</summary>
    public static TTab Of<TTab>() where TTab : TabWorker
    {
        return All.OfType<TTab>().First();
    }

    protected abstract bool AppliesTo(object target);

    /// <summary>
    ///     Describes the layout. Called once, so what is added here is the same for every object.
    /// </summary>
    protected abstract void Describe(LayoutContainer b);

    /// <summary>The tabs of <paramref name="target" /> that have something to show, in order.</summary>
    internal static List<TabWorker> For(object target)
    {
        // Sorted once; a stable sort, so tabs of the same priority stay as found.
        _byPriority ??= [.. All.OrderBy(t => t.Priority)];
        var tabs = new List<TabWorker>();
        foreach (var tab in _byPriority)
            if (tab.AppliesTo(target) && tab.IsVisible(target))
                tabs.Add(tab);
        return tabs;
    }

    /// <summary>Whether the tab has anything to show for <paramref name="target" />.</summary>
    private bool IsVisible(object target)
    {
        return Layout.Applies(target) || SlotHost.Has(Bottom.Id, target);
    }

    /// <summary>The sections of the tab that apply to <paramref name="target" />, as its layout holds them.</summary>
    internal List<SectionWorker> SectionsFor(object target)
    {
        var sections = new List<SectionWorker>();
        Layout.Collect(target, sections);
        return sections;
    }

    internal void Draw(UIBranch b, object target, IEditorContext ctx)
    {
        Layout.DrawRoot(b, target, ctx);
        SlotHost.Draw(b, Bottom.Id, target, ctx, null);
    }
}

/// <summary>A <see cref="TabWorker" /> for one type of object.</summary>
public abstract class TabWorker<T>(string id, string label, int priority = 0)
    : TabWorker(id, label, priority, static slotId => new Slot<T>(slotId))
    where T : class
{
    protected override bool AppliesTo(object target)
    {
        return target is T;
    }
}