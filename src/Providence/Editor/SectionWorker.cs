using Verse;
using Void;

namespace Providence;

public abstract class SectionWorker(string label, SectionCategory? cat = null)
{
    private static List<SectionWorker>? _all;

    /// <summary>
    ///     Read externally to calculate height of a section. Can be set.
    /// </summary>
    public float Height = 100f;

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
    public static List<SectionWorker> All => _all ??= Discover();

    public string Label { get; } = label;
    /// <summary>The tab the section is in; <see cref="SectionCategory.General" /> unless it says otherwise.</summary>
    public SectionCategory Category { get; } = cat ?? SectionCategory.General;

    /// <summary>
    ///     Where the section comes in its tab when it is not placed by a layout, lowest first; sections with the same order
    ///     go by label. The convention is steps of 10, so one can be slipped in between.
    /// </summary>
    public virtual int Order => 0;

    private static List<SectionWorker> Discover()
    {
        var workers = new List<SectionWorker>();
        foreach (var type in typeof(SectionWorker).AllSubclassesNonAbstract())
            try
            {
                if (!RequiresModAttribute.Satisfied(type)) continue;
                workers.Add((SectionWorker)Activator.CreateInstance(type)!);
            }
            catch (Exception e)
            {
                Log.Error($"[Providence] Could not create the section {type.FullName} (from {ModOrigin.Of(type)}), " +
                          $"so it is left out:\n{e}");
            }

        return workers;
    }

    public static IEnumerable<SectionWorker> For(object obj)
    {
        return All.Where(w => SectionGuard.Show(w, obj));
    }

    public static IEnumerable<IGrouping<SectionCategory, SectionWorker>> ForCategorised(object obj)
    {
        return For(obj)
            .OrderBy(s => s.Order)
            .ThenBy(s => s.Label, StringComparer.CurrentCultureIgnoreCase)
            .GroupBy(s => s.Category)
            .OrderBy(g => g.Key.Priority);
    }

    public abstract bool ShowFor(object obj);
    public abstract void DrawSectionContents(UIBranch b, object obj, IEditorContext ctx);
}

public abstract class SectionWorker<T>(string label, SectionCategory? cat = null) : SectionWorker(label, cat)
    where T : class
{
    public override bool ShowFor(object obj)
    {
        return obj is T;
    }

    public override void DrawSectionContents(UIBranch b, object obj, IEditorContext ctx)
    {
        DrawSectionContents(b, (T)obj, ctx);
    }

    public abstract void DrawSectionContents(UIBranch b, T t, IEditorContext ctx);
}

/// <summary>
///     A section added by a mod. A layout does not place it by name (it knows nothing of it): it goes into the
///     <see cref="Slot" /> it names, or at the bottom of its tab when it names none. It draws its own heading, if it
///     wants one, and can give itself a <see cref="Style" /> for the slot to fit it in.
/// </summary>
public abstract class ModSectionWorker : SectionWorker
{
    private protected ModSectionWorker(string label, SectionCategory category) : base(label, category)
    {
        SlotId = SlotHost.BottomId(category);
    }

    private protected ModSectionWorker(string label, Slot slot) : base(label, slot.Category)
    {
        SlotId = slot.Id;
    }

    internal string SlotId { get; }

    /// <summary>Style of the section's own container, to fit the slot it is in (spanning grid columns, say).</summary>
    public virtual Style? Style => null;
}

/// <inheritdoc cref="ModSectionWorker" />
public abstract class ModSectionWorker<T> : ModSectionWorker where T : class
{
    /// <summary>A section at the bottom of <paramref name="category" />.</summary>
    protected ModSectionWorker(string label, SectionCategory? category = null) : base(label,
        category ?? SectionCategory.General)
    {
    }

    /// <summary>A section in <paramref name="slot" />, which also says which tab it is in.</summary>
    protected ModSectionWorker(string label, Slot<T> slot) : base(label, slot)
    {
    }

    public override bool ShowFor(object obj)
    {
        return obj is T;
    }

    public override void DrawSectionContents(UIBranch b, object obj, IEditorContext ctx)
    {
        DrawSectionContents(b, (T)obj, ctx);
    }

    public abstract void DrawSectionContents(UIBranch b, T t, IEditorContext ctx);
}
