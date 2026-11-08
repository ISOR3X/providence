using Verse;

namespace Providence;

/// <summary>What sections can see of the editor.</summary>
public interface IEditorContext
{
    void Navigate(object to);

    Window Window { get; }
}
