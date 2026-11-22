using Verse;

namespace Providence;

/// <summary>What sections can see of the editor.</summary>
public interface IEditorContext
{
    Window Window { get; }

    /// <summary>
    ///     Whether the object is one that is only made and not given yet (what an add picker previews), so editing it
    ///     does not reach the world. See <see cref="DraftContext" />.
    /// </summary>
    bool IsDraft => false;

    void Navigate(object to);
}

/// <summary>An editor context that marks what is drawn with it as a draft (see <see cref="IEditorContext.IsDraft" />).</summary>
public sealed class DraftContext(IEditorContext inner) : IEditorContext
{
    public Window Window => inner.Window;

    public bool IsDraft => true;

    public void Navigate(object to)
    {
        inner.Navigate(to);
    }
}
