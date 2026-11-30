// The runner, what a test is and how it says what is wrong are Void's.
global using Void.Dev.Tests;
global using static Void.Dev.Tests.TestAssert;
using Verse;

namespace Providence.Tests;

/// <summary>What Providence's tests share: its suites, a pawn to work on and a folder to write to.</summary>
internal static class TestFixture
{
    /// <summary>Adds Providence's suites to the run, which starts with an empty preset folder.</summary>
    public static void Register()
    {
        TestRunner.Register(
            [
                PersistenceTests.Cases, PlacementTests.Cases, ExplorerTests.Cases, SectionTests.Cases,
                ComponentTests.Cases, FitTests.Cases, GeneDraftTests.Cases, ApparelDraftTests.Cases,
                ApparelSessionTests.Cases
            ],
            () =>
            {
                if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            });
    }

    /// <summary>A colonist of the loaded save; always the same one.</summary>
    public static Pawn Colonist => Find.CurrentMap.mapPawns.FreeColonists.First();

    /// <summary>Where the tests write their preset files; emptied before a run.</summary>
    public static string Dir => Path.Combine(GenFilePaths.SaveDataFolderPath, "Providence", "Tests");

    public static Pawn SaveAndLoad(Pawn pawn, string name, string dir)
    {
        var path = PersistenceUtility.SavePawn(pawn, name, dir) ?? throw new InvalidOperationException("save failed");
        return PersistenceUtility.LoadPawn(path) ?? throw new InvalidOperationException("load failed");
    }
}
