using Verse;
using Void;

namespace Providence;

public abstract class SectionWorker(string label, SectionCategory cat)
{
    private static List<SectionWorker>? _all;

    /// <summary>
    ///     Read externally to calculate height of a section. Can be set.
    /// </summary>
    public float Height = 100f;

    /// <summary>Every concrete SectionWorker, instantiated once on first use.</summary>
    public static List<SectionWorker> All => _all ??=
    [
        .. typeof(SectionWorker)
            .AllSubclassesNonAbstract()
            .Select(t => (SectionWorker)Activator.CreateInstance(t)!)
    ];

    public string Label { get; } = label;
    public SectionCategory Category { get; } = cat;

    public static IEnumerable<SectionWorker> For(object obj)
    {
        return All.Where(w => w.ShowFor(obj));
    }

    public static IEnumerable<IGrouping<SectionCategory, SectionWorker>> ForCategorised(object obj)
    {
        return For(obj).GroupBy(s => s.Category).OrderBy(g => g.Key.Priority);
    }

    public abstract bool ShowFor(object obj);
    public abstract void DrawSectionContents(UIBranch b, object obj, IEditorContext ctx);
}

public abstract class SectionWorker<T>(string label, SectionCategory cat) : SectionWorker(label, cat) where T : class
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