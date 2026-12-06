using Void;

namespace Providence;

/// <summary>One tab the editor shows for an object.</summary>
internal sealed class TabEntry(TabWorker tab, object target) : IEquatable<TabEntry>
{
    public string Id => tab.Id;
    public string Label => tab.Label;
    public int Priority => tab.Priority;

    /// <summary>The sections the tab holds for the object, for a test to check that none was left out.</summary>
    public IReadOnlyCollection<SectionWorker> Sections => tab.SectionsFor(target);

    /// <summary>Draws the tab.</summary>
    public void Draw(UIBranch b, object obj, IEditorContext ctx)
    {
        tab.Draw(b, obj, ctx);
    }

    // A tab is found anew every frame; the window knows the open one by its id.
    public bool Equals(TabEntry? other)
    {
        return other is not null && other.Id == Id;
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as TabEntry);
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}

internal static class TabWorkers
{
    /// <summary>The tabs of an object that have something to show, in order.</summary>
    public static List<TabEntry> For(object target)
    {
        // A stable sort: tabs of the same priority stay as found.
        return
        [
            .. TabWorker.All
                .Where(t => t.AppliesTo(target) && t.IsVisible(target))
                .OrderBy(t => t.Priority)
                .Select(t => new TabEntry(t, target))
        ];
    }
}
