using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Void;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>
///     The extension points for sections: that a layout places every section of its own, that sections of mods get a
///     slot (or the bottom of the tab) and are drawn there, and that one that throws costs only itself. The sections of
///     mods are stood in for by the fakes below, which are inert unless <see cref="TestSections.Enabled" />.
/// </summary>
internal static class SectionTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("sections", "every section of the app is placed by its layout", Coverage);
        yield return new TestCase("sections", "every tab of every kind of object draws", EveryTabDraws);
        yield return new TestCase("sections", "sections of mods go in their slots, or at the bottom", ModSections);
        yield return new TestCase("sections", "a section that throws is replaced by a notice and turned off", Throwing);
        yield return new TestCase("sections", "slot ids are unique; RequiresMod follows the mod", Registry);
        yield return new TestCase("sections", "an extension point finds what it can create, and logs what it cannot",
            Extensions);
    }

    private static void Extensions()
    {
        // Looked at here for the first time, so the one that throws logs during this test and not before.
        var found = ExtensionPoint<TestSections.ITestPoint>.All;
        Expect(found.Count == 1 && found[0] is TestSections.FakePoint, $"{found.Count} found, expected only the one that works");
        Expect(ExtensionPoint<TestSections.ITestPoint>.First == found[0], "First is not one of those found");
        var mine = Errors.Where(e => e.Contains("FakeCtorThrows")).ToList();
        Expect(mine.Count == 1, $"{mine.Count} errors logged for the one that cannot be created");
        Expect(mine.All(e => e.Contains("Providence")), "the error does not say which mod it is from");
        Errors.RemoveAll(e => e.Contains("FakeCtorThrows"));
        Expect(ExtensionPoint<TestSections.INobodyImplements>.First == null, "First is not null when nothing implements it");
    }

    private static List<object> Targets()
    {
        var map = Find.CurrentMap;
        var targets = new List<object>
            { Colonist, map, Faction.OfPlayer, Find.World, Current.Game, MockObject.Instance };
        var thing = map.listerThings.AllThings.FirstOrDefault(t => t is not Pawn && t.def.category == ThingCategory.Item);
        if (thing != null) targets.Add(thing);
        var hediff = Colonist.health.hediffSet.hediffs.FirstOrDefault();
        if (hediff != null) targets.Add(hediff);
        return targets;
    }

    /// <summary>
    ///     A layout that arranges a tab as a tree has to name every section of that tab, or the section is never drawn:
    ///     there is no safety net that stacks the ones it forgot. Layouts that draw by hand are not checked.
    /// </summary>
    private static void Coverage()
    {
        foreach (var target in Targets())
        {
            var layout = ObjectLayout.For(target);
            var byHand = typeof(ObjectLayout).GetMethod("DrawBody", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var drawsByHand = layout.GetType().GetMethod("DrawBody", BindingFlags.NonPublic | BindingFlags.Instance)!
                .DeclaringType != byHand.DeclaringType;
            if (drawsByHand) continue;

            foreach (var tab in SectionWorker.ForCategorised(target))
            {
                var tree = layout.Arrange(tab.Key, target);
                // No tree: the tab is stacked, which draws all of it.
                if (tree == null) continue;

                var sections = new HashSet<Type>();
                tree.Collect(sections, []);
                foreach (var worker in tab)
                    if (worker is not ModSectionWorker && !sections.Any(t => t.IsInstanceOfType(worker)))
                        Expect(false, $"{worker.GetType().Name} is in the {tab.Key.Label} tab of " +
                                      $"{target.GetType().Name} but {layout.GetType().Name} does not place it");
            }
        }
    }

    private static void EveryTabDraws()
    {
        foreach (var target in Targets())
        foreach (var tab in SectionWorker.ForCategorised(target))
        {
            var before = Errors.Count;
            var nodes = Build(target, tab);
            Expect(nodes > 0, $"the {tab.Key.Label} tab of {target.GetType().Name} drew nothing");
            // A section that throws is caught and logged, so look for that too, not only for an escaped exception.
            Expect(Errors.Count == before, $"the {tab.Key.Label} tab of {target.GetType().Name} logged errors");
        }
    }

    private static void ModSections()
    {
        TestSections.Enabled = true;
        try
        {
            TestSections.Drawn.Clear();
            var pawn = Colonist;
            var categories = SectionWorker.ForCategorised(pawn).ToList();
            var general = categories.First(g => g.Key == SectionCategory.General);
            var own = categories.FirstOrDefault(g => g.Key == TestSections.OwnCategory);
            Expect(own != null, "a section in a category of its own did not make a tab");

            Build(pawn, general);
            foreach (var name in new[] { "bottom", "identity", "host", "guest" })
                Expect(TestSections.Drawn.GetValueOrDefault(name) == 1,
                    $"fake '{name}' was drawn {TestSections.Drawn.GetValueOrDefault(name)} times, not once");
            Expect(!TestSections.Drawn.ContainsKey("own"), "a section was drawn in a tab it is not in");

            if (own != null) Build(pawn, own);
            Expect(TestSections.Drawn.GetValueOrDefault("own") == 1, "the section of the tab of its own was not drawn");

            // Not a pawn's: left out of its tabs.
            var thing = Find.CurrentMap.listerThings.AllThings.First(t => t is not Pawn);
            Expect(SectionWorker.For(thing).All(w => w is not ModSectionWorker { Label: "Fake bottom" }),
                "a section of pawns is shown for a thing");
        }
        finally
        {
            TestSections.Enabled = false;
            TestSections.Drawn.Clear();
        }
    }

    private static void Throwing()
    {
        TestSections.Enabled = true;
        TestSections.Throws = true;
        try
        {
            SectionGuard.Reset();
            var pawn = Colonist;
            var general = SectionWorker.ForCategorised(pawn).First(g => g.Key == SectionCategory.General);
            // Past the limit, so it is turned off and does not keep logging.
            for (var i = 0; i < 5; i++) Build(pawn, general);

            var draws = SectionWorker.All.OfType<TestSections.FakeThrowsInDraw>().Single();
            var shows = SectionWorker.All.OfType<TestSections.FakeThrowsInShow>().Single();
            Expect(draws.DrawDisabled, "the section that throws in draw was not turned off");
            Expect(shows.ShowDisabled, "the section that throws in ShowFor was not turned off");
            Expect(TestSections.Drawn.GetValueOrDefault("bottom") == 5, "the other sections stopped drawing");

            // Expected, and once per section and place, however many frames it keeps throwing.
            var mine = Errors.Where(e => e.Contains("FakeThrows")).ToList();
            Expect(mine.Count is >= 2 and <= 4, $"{mine.Count} errors logged for two throwing sections");
            Expect(mine.All(e => e.Contains("Providence")), "an error does not say which mod it is from");
            Errors.RemoveAll(e => e.Contains("FakeThrows"));

            // And the editor opened anew tries them again.
            SectionGuard.Reset();
            Expect(!draws.DrawDisabled && !shows.ShowDisabled, "reopening the editor did not forgive the sections");
        }
        finally
        {
            TestSections.Enabled = false;
            TestSections.Throws = false;
            TestSections.Drawn.Clear();
            SectionGuard.Reset();
        }
    }

    private static void Registry()
    {
        var threw = false;
        try
        {
            _ = new Slot<Pawn>(PawnLayout.Slots.Identity.Id, SectionCategory.General);
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }

        Expect(threw, "a second slot with the same id was accepted");
        Expect(RequiresModAttribute.Satisfied(typeof(TestSections.FakeBottom)), "a section without a requirement is left out");
        Expect(!RequiresModAttribute.Satisfied(typeof(TestSections.FakeNeedsMissingMod)),
            "a section for a mod that is not there is created");
        Expect(SectionWorker.All.All(w => w is not TestSections.FakeNeedsMissingMod),
            "a section for a mod that is not there was discovered");
    }

    /// <summary>Builds one tab the way the editor does, and returns how many nodes it came to.</summary>
    private static int Build(object target, IGrouping<SectionCategory, SectionWorker> tab)
    {
        using var tree = new UITree();
        var scope = new LayoutScope(target, new TestContext(), tab.Key, [.. tab]);
        tree.Build(b => ObjectLayout.For(target).DrawCategory(b, scope));
        return tree.NodeCount;
    }

    private sealed class TestContext : IEditorContext
    {
        // Only what a click would reach, which a build never does.
        public Window Window => throw new NotSupportedException();

        public void Navigate(object to)
        {
        }
    }
}

/// <summary>
///     Sections standing in for those of mods: one for each way of being placed, and two that fail. They are inert
///     (and so left out of every tab) unless a test enables them.
/// </summary>
internal static class TestSections
{
    public static readonly SectionCategory OwnCategory = new("tests", "Tests", 500);

    /// <summary>A slot declared by a "mod" for another "mod" to put sections in.</summary>
    public static readonly Slot<Pawn> Extra = new("providence.tests.extra", SectionCategory.General);

    public static bool Enabled;
    public static bool Throws;

    /// <summary>How often each fake was drawn.</summary>
    public static readonly Dictionary<string, int> Drawn = [];

    private static void Count(string name)
    {
        Drawn[name] = Drawn.GetValueOrDefault(name) + 1;
    }

    internal sealed class FakeBottom() : ModSectionWorker<Pawn>("Fake bottom")
    {
        public override bool ShowFor(object obj)
        {
            return Enabled && obj is Pawn;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
            Count("bottom");
        }
    }

    internal sealed class FakeIdentity() : ModSectionWorker<Pawn>("Fake identity", PawnLayout.Slots.Identity)
    {
        public override bool ShowFor(object obj)
        {
            return Enabled && obj is Pawn;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
            Count("identity");
        }
    }

    /// <summary>A section that hosts a slot, and one in it from "another mod".</summary>
    internal sealed class FakeHost() : ModSectionWorker<Pawn>("Fake host")
    {
        public override bool ShowFor(object obj)
        {
            return Enabled && obj is Pawn;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
            Count("host");
            SlotHost.Draw(b, Extra, t, ctx);
        }
    }

    internal sealed class FakeGuest() : ModSectionWorker<Pawn>("Fake guest", Extra)
    {
        public override bool ShowFor(object obj)
        {
            return Enabled && obj is Pawn;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
            Count("guest");
        }
    }

    internal sealed class FakeOwnCategory() : ModSectionWorker<Pawn>("Fake own", OwnCategory)
    {
        public override bool ShowFor(object obj)
        {
            return Enabled && obj is Pawn;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
            Count("own");
        }
    }

    internal sealed class FakeThrowsInDraw() : ModSectionWorker<Pawn>("Fake throws in draw")
    {
        public override bool ShowFor(object obj)
        {
            return Enabled && Throws && obj is Pawn;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
            b.Div(b2 => throw new InvalidOperationException("FakeThrows: on purpose, in draw"));
        }
    }

    internal sealed class FakeThrowsInShow() : ModSectionWorker<Pawn>("Fake throws in show")
    {
        public override bool ShowFor(object obj)
        {
            if (Enabled && Throws) throw new InvalidOperationException("FakeThrows: on purpose, in ShowFor");
            return false;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
        }
    }

    internal interface ITestPoint;

    internal interface INobodyImplements;

    internal sealed class FakePoint : ITestPoint;

    internal sealed class FakeCtorThrows : ITestPoint
    {
        public FakeCtorThrows()
        {
            throw new InvalidOperationException("FakeCtorThrows: on purpose");
        }
    }

    [RequiresMod("providence.tests.not.a.mod")]
    internal sealed class FakePointNeedsMissingMod : ITestPoint;

    [RequiresMod("providence.tests.not.a.mod")]
    internal sealed class FakeNeedsMissingMod() : ModSectionWorker<Pawn>("Fake needs a mod")
    {
        public override bool ShowFor(object obj)
        {
            return true;
        }

        public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
        {
        }
    }
}
