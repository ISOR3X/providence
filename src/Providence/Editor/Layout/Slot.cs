using Verse;
using Void;

namespace Providence;

/// <summary>
///     A place in a tab where sections from other mods can be put: a layout hosts one (<c>Slot</c> of
///     <see cref="LayoutBranch" />,
///     or <see cref="SlotHost.Draw{T}" /> from code), and a <see cref="SlottedSectionWorker{T}" /> names it to appear
///     there.
///     <para>
///         A slot is a static field, so a section refers to it by name in code (a typo does not compile) and one mod can
///         use a slot another declared. Its id is global, so prefix it with your mod's: a second slot with the same id
///         throws. Every tab also has a slot at its bottom (<see cref="TabWorker.Bottom" />).
///     </para>
/// </summary>
public abstract class Slot
{
    private static readonly Dictionary<string, Slot> Registry = [];

    private protected Slot(string id)
    {
        if (Registry.TryGetValue(id, out var other))
            throw new InvalidOperationException(
                $"[Providence] A second slot has the id '{id}' (the first is for {other.TargetType.Name}).");
        Registry[id] = this;
        Id = id;
    }

    public string Id { get; }

    protected abstract Type TargetType { get; }

    public override string ToString()
    {
        return Id;
    }
}

/// <summary>A <see cref="Slot" /> in the tab of a <typeparamref name="T" />, for sections of a <typeparamref name="T" />.</summary>
public sealed class Slot<T>(string id) : Slot(id) where T : class
{
    protected override Type TargetType => typeof(T);
}

/// <summary>Draws the sections that were put in a slot.</summary>
public static class SlotHost
{
    private const int MaxDepth = 8;

    // Sections by the slot they are in, in the order they are drawn. Built once, with the workers.
    private static Dictionary<string, List<SlottedSectionWorker>>? _bySlot;

    private static int _depth;

    private static Dictionary<string, List<SlottedSectionWorker>> BySlot => _bySlot ??= Index();

    private static Dictionary<string, List<SlottedSectionWorker>> Index()
    {
        return SectionWorker.All.OfType<SlottedSectionWorker>()
            .GroupBy(w => w.SlotId)
            .ToDictionary(g => g.Key, g => g
                .OrderBy(w => w.Order)
                .ThenBy(w => w.GetType().FullName, StringComparer.Ordinal).ToList());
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

    /// <summary>Draws a slot, and returns whether anything was drawn.</summary>
    internal static bool Draw(UIBranch b, string id, object target, IEditorContext ctx, Style? style)
    {
        if (!BySlot.TryGetValue(id, out var workers)) return false;

        // Asked once for each section: a container is only opened for sections that show.
        List<SlottedSectionWorker>? shown = null;
        foreach (var w in workers)
            if (SectionGuard.Show(w, target))
                (shown ??= []).Add(w);
        if (shown == null) return false;

        if (_depth >= MaxDepth)
        {
            Log.ErrorOnce($"[Providence] Slot '{id}' is hosted {MaxDepth} deep; a section hosts a slot it is in.",
                id.GetHashCode());
            return false;
        }

        _depth++;
        try
        {
            if (style == null) DrawSections(b, shown, target, ctx);
            else b.Div(b2 => DrawSections(b2, shown, target, ctx), style: style, id: "slot:" + id);
        }
        finally
        {
            _depth--;
        }

        return true;
    }

    private static void DrawSections(UIBranch b, List<SlottedSectionWorker> shown, object target, IEditorContext ctx)
    {
        foreach (var w in shown) LayoutScope.DrawWorker(b, w, target, ctx, w.Style);
    }
}