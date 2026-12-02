using Verse;
using Void;

namespace Providence;

/// <summary>
///     A place in a tab where sections from other mods can be put: a layout hosts one (<c>Slot</c> of <see cref="LayoutBranch" />,
///     or <see cref="SlotHost.Draw{T}" /> from code), and a <see cref="ModSectionWorker{T}" /> names it to appear there.
///     <para>
///         A slot is a static field, so a section refers to it by name in code (a typo does not compile) and one mod can
///         use a slot another declared. Its id is global, so prefix it with your mod's: a second slot with the same id
///         throws. Every tab also has an implicit slot at its bottom, which is where a section with no slot goes.
///     </para>
/// </summary>
public abstract class Slot
{
    private static readonly Dictionary<string, Slot> Registry = [];

    private protected Slot(string id, SectionCategory category)
    {
        if (Registry.TryGetValue(id, out var other))
            throw new InvalidOperationException(
                $"[Providence] A second slot has the id '{id}' (the first is for {other.TargetType.Name}).");
        Registry[id] = this;
        Id = id;
        Category = category;
    }

    public string Id { get; }

    /// <summary>The tab the slot is in; a section in it is in that tab too.</summary>
    public SectionCategory Category { get; }

    internal abstract Type TargetType { get; }

    public override string ToString()
    {
        return Id;
    }
}

/// <summary>A <see cref="Slot" /> in the tab of a <typeparamref name="T" />, for sections of a <typeparamref name="T" />.</summary>
public sealed class Slot<T>(string id, SectionCategory category) : Slot(id, category) where T : class
{
    internal override Type TargetType => typeof(T);
}

/// <summary>Draws the sections that were put in a slot.</summary>
public static class SlotHost
{
    private const int MaxDepth = 8;

    // Sections by the slot they are in, in the order they are drawn. Built once, with the workers.
    private static Dictionary<string, List<ModSectionWorker>>? _bySlot;

    private static Dictionary<string, List<ModSectionWorker>> BySlot => _bySlot ??= Index();

    private static int _depth;

    private static Dictionary<string, List<ModSectionWorker>> Index()
    {
        return SectionWorker.All.OfType<ModSectionWorker>()
            .GroupBy(w => w.SlotId)
            .ToDictionary(g => g.Key, g => g
                .OrderBy(w => w.Order)
                .ThenBy(w => w.Label, StringComparer.CurrentCultureIgnoreCase).ToList());
    }

    internal static string BottomId(SectionCategory category)
    {
        return "bottom:" + category.Id;
    }

    /// <summary>
    ///     Draws the sections in <paramref name="slot" /> that apply to <paramref name="target" />, in a container with
    ///     <paramref name="style" />, or straight into <paramref name="b" /> without one (what a grid that lays the sections
    ///     out itself wants). Nothing is drawn, container included, when there are none.
    ///     <para>A section can host a slot too, which is how one mod's slot ends up in another's section.</para>
    /// </summary>
    public static void Draw<T>(UIBranch b, Slot<T> slot, T target, IEditorContext ctx, Style? style = null)
        where T : class
    {
        Draw(b, slot.Id, target, ctx, style);
    }

    /// <summary>Whether anything would be drawn by <see cref="Draw{T}" />.</summary>
    public static bool Has<T>(Slot<T> slot, T target) where T : class
    {
        return Has(slot.Id, target);
    }

    internal static bool Has(string id, object target)
    {
        if (!BySlot.TryGetValue(id, out var workers)) return false;
        foreach (var w in workers)
            if (SectionGuard.Show(w, target))
                return true;
        return false;
    }

    internal static void DrawBottom(UIBranch b, LayoutScope scope)
    {
        Draw(b, BottomId(scope.Category), scope.Target, scope.Context, null);
    }

    internal static void Draw(UIBranch b, string id, object target, IEditorContext ctx, Style? style)
    {
        if (!Has(id, target)) return;
        if (_depth >= MaxDepth)
        {
            Log.ErrorOnce($"[Providence] Slot '{id}' is hosted {MaxDepth} deep; a section hosts a slot it is in.",
                id.GetHashCode());
            return;
        }

        _depth++;
        try
        {
            if (style == null) DrawSections(b, id, target, ctx);
            else b.Div(b2 => DrawSections(b2, id, target, ctx), style: style, id: "slot:" + id);
        }
        finally
        {
            _depth--;
        }
    }

    private static void DrawSections(UIBranch b, string id, object target, IEditorContext ctx)
    {
        foreach (var w in BySlot[id])
            if (SectionGuard.Show(w, target))
                LayoutScope.DrawWorker(b, w, target, ctx, false, false, w.Style);
    }
}
