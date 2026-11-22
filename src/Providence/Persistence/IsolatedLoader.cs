using Verse;

namespace Providence;

/// <summary>
///     A load whose references can only reach what is in the file. The game resolves a reference through a directory of
///     everything loaded; this swaps in a fresh one for the duration of the load, so a reference to something outside
///     the file (another pawn, a faction, an ideo, a policy) comes back null instead of finding a live object, and
///     restores the game's own directory when disposed.
///     <para>
///         <see cref="Loaded" /> is exactly the objects the file created, and so the only ones that may be given new
///         ids: the game's directory registers them while finalizing and clears itself afterwards, so they are taken
///         from the list it registers them from.
///     </para>
/// </summary>
public sealed class IsolatedLoader : IDisposable
{
    private readonly CrossRefHandler _crossRefs;
    private readonly LoadedObjectDirectory _original;

    private IsolatedLoader()
    {
        _crossRefs = Scribe.loader.crossRefs;
        _original = _crossRefs.loadedObjectDirectory;
        _crossRefs.loadedObjectDirectory = new LoadedObjectDirectory();
    }

    /// <summary>What the file loaded that can be referenced, as of <see cref="FinalizeLoading" />.</summary>
    public IReadOnlyList<ILoadReferenceable> Loaded { get; private set; } = [];

    public void Dispose()
    {
        _crossRefs.loadedObjectDirectory = _original;
    }

    /// <summary>Call after <c>InitLoading</c>, before anything is read; dispose when the load is over.</summary>
    public static IsolatedLoader Begin()
    {
        return new IsolatedLoader();
    }

    public void FinalizeLoading()
    {
        // Finalizing empties the list, so what the file loaded is taken first.
        Loaded = [.. _crossRefs.crossReferencingExposables.OfType<ILoadReferenceable>()];
        Scribe.loader.FinalizeLoading();
    }
}
