using System.Runtime.CompilerServices;
using Verse;

namespace Providence;

/// <summary>
///     What the editor has open and where it has been, which belongs to one game: kept into the next (a save loaded, a new
///     game started after going back to the menu) it would point at objects of a game that is gone. So each game has its
///     own, found with <see cref="Current" />, and it goes away with its game. This is not a game component, which would
///     be written into every savegame.
/// </summary>
internal sealed class EditorState
{
    // Weak in both directions: the editor must not keep a finished game, or what was open in it, alive.
    private static readonly ConditionalWeakTable<Game, EditorState> PerGame = new();

    /// <summary>With no game (the main menu) there is only the mock to open, which belongs to no game.</summary>
    private static readonly EditorState NoGame = new();

    /// <summary>The editor's state in the game being played, or the one the main menu shares.</summary>
    public static EditorState Current =>
        Verse.Current.Game is { } game ? PerGame.GetValue(game, _ => new EditorState()) : NoGame;

    /// <summary>
    ///     WeakReference so when an object is dropped no exception is raised and instead we can safely handle it.
    /// </summary>
    public System.WeakReference<object> Target { get; } = new(null!);

    public HistoryStack History { get; } = new();
}