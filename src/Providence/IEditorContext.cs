using Verse;

namespace Providence;

/// <summary>What sections can see of the editor.</summary>
public interface IEditorContext
{
    Window Window { get; }

    void Navigate(object to);
}
