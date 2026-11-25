using Verse;

namespace Providence.Tests;

/// <summary>One test: the suite it belongs to, its name, and what it does.</summary>
internal sealed record TestCase(string Suite, string Name, Action Run, bool NeedsPaint = false);

/// <summary>
///     What the tests share: a pawn to work on, a folder to write to, and the way a test says what is wrong. A test
///     fails on anything it <see cref="Expect" />s that is not so, on an exception, and on any error the game logs
///     while it runs (see <see cref="Errors" />).
/// </summary>
internal static class TestFixture
{
    /// <summary>What the running test has found wrong so far.</summary>
    public static readonly List<string> Problems = [];

    /// <summary>The errors the game logged since the running test started.</summary>
    public static readonly List<string> Errors = [];

    /// <summary>A colonist of the loaded save; always the same one.</summary>
    public static Pawn Colonist => Find.CurrentMap.mapPawns.FreeColonists.First();

    /// <summary>Where the tests write their preset files; emptied before a run.</summary>
    public static string Dir => Path.Combine(GenFilePaths.SaveDataFolderPath, "Providence", "Tests");

    public static void Expect(bool ok, string problem)
    {
        if (!ok) Problems.Add(problem);
    }

    public static Pawn SaveAndLoad(Pawn pawn, string name, string dir)
    {
        var path = PersistenceUtility.SavePawn(pawn, name, dir) ?? throw new InvalidOperationException("save failed");
        return PersistenceUtility.LoadPawn(path) ?? throw new InvalidOperationException("load failed");
    }
}
