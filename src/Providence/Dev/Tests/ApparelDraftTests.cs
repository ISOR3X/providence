using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>The apparel picker's draft: what it says the pawn would wear, and what applying it does.</summary>
internal static class ApparelDraftTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("apparel", "the piece toggled on last wins and the pawn is left alone", Priority);
        yield return new TestCase("apparel", "edits go to a copy until applied", Edits);
        yield return new TestCase("apparel", "applying destroys, puts on and leaves out", Applies);
        yield return new TestCase("apparel", "the issues are about what the draft would do", Issues);
        yield return new TestCase("apparel", "the picker draws with a draft of every state", Draws,
            NeedsPaint: true);
    }

    // A shirt, two other defs that cannot be worn with it or each other, and pants that can be worn with all three.
    private static (ThingDef shirt, ThingDef a, ThingDef c, ThingDef pants) Defs(Pawn pawn)
    {
        bool Together(ThingDef x, ThingDef y)
        {
            return ApparelUtility.CanWearTogether(x, y, pawn.RaceProps.body);
        }

        var shirt = ThingDef.Named("Apparel_BasicShirt");
        var pants = ThingDef.Named("Apparel_Pants");
        var wearable = DefDatabase<ThingDef>.AllDefs.Where(d =>
            d.IsApparel && d.apparel.developmentalStageFilter.Has(pawn.DevelopmentalStage) &&
            ApparelUtility.HasPartsToWear(pawn, d) && d.apparel.gender == Gender.None).ToList();
        var inTheWay = wearable.Where(d => d != shirt && !Together(d, shirt) && Together(d, pants)).ToList();
        var a = inTheWay.First(d => inTheWay.Any(o => o != d && !Together(d, o)));
        return (shirt, a, inTheWay.First(o => o != a && !Together(a, o)), pants);
    }

    private static Pawn Dressed(string name, out ThingDef shirt, out ThingDef a, out ThingDef c, out ThingDef pants)
    {
        var pawn = SaveAndLoad(Colonist, name, Dir);
        pawn.apparel.DestroyAll();
        (shirt, a, c, pants) = Defs(pawn);
        foreach (var def in new[] { shirt, pants })
            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)), false);
        return pawn;
    }

    private static void Priority()
    {
        var pawn = Dressed("apparel1", out var shirt, out var a, out var c, out _);
        var worn = pawn.apparel.WornApparel.ToList();
        var draft = new ApparelDraft(pawn);
        Expect(!draft.HasChanges, "a new draft has changes");

        string States()
        {
            return string.Join(" ", new[] { shirt, a, c }.Select(d => draft.EntryFor(d)?.State.ToString() ?? "-"));
        }

        void Step(ThingDef def, string expected, string what)
        {
            draft.Toggle(def);
            var states = States();
            Expect(states == expected, $"{what}: shirt, A and C are {states}, expected {expected}");
        }

        Step(a, "Removed Added -", "adding A over the shirt");
        Step(c, "Removed Overridden Added", "then adding C");
        Step(c, "Removed Added Dropped", "taking C back");
        Step(c, "Removed Overridden Added", "adding C again");
        Step(shirt, "Worn Overridden Overridden", "putting the shirt back");
        Step(shirt, "Removed Overridden Added", "taking the shirt off");
        Step(a, "Removed Added Overridden", "picking the overridden A");
        Expect(pawn.apparel.WornApparel.SequenceEqual(worn), "the draft changed the pawn");

        Step(a, "Removed Dropped Added", "taking A back");
        Step(c, "Removed Dropped Dropped", "taking C back with the shirt off");
        Step(shirt, "Worn Dropped Dropped", "putting the shirt back on");
        Expect(!draft.HasChanges, "a draft that is back where it started has changes");

        // Removing takes an overridden addition out, where toggling would have put it on.
        draft.Toggle(a);
        draft.Toggle(c);
        draft.Remove(draft.EntryFor(a)!);
        Expect(States() == "Removed Dropped Added", $"removing the overridden A left {States()}");
        draft.Remove(draft.EntryFor(c)!);
        Expect(States() == "Worn Dropped Dropped", $"removing C left {States()}");
        draft.Remove(draft.EntryFor(shirt)!);
        Expect(States() == "Removed Dropped Dropped", $"removing the shirt left {States()}");
    }

    private static void Edits()
    {
        var pawn = Dressed("apparel2", out var shirt, out _, out _, out _);
        var worn = pawn.apparel.WornApparel.First(w => w.def == shirt);
        worn.HitPoints = worn.MaxHitPoints;
        worn.TryGetComp<CompQuality>().SetQuality(QualityCategory.Normal, ArtGenerationContext.Outsider);
        var stuff = worn.Stuff;
        var draft = new ApparelDraft(pawn);
        var entry = draft.EntryFor(shirt)!;

        Expect(entry.Item != worn && entry.Item.Stuff == stuff && entry.Item.HitPoints == worn.HitPoints,
            "the copy is not like the worn piece");

        var other = GenStuff.AllowedStuffsFor(shirt).First(s => s != stuff);
        entry.Item.SetStuffDirect(other);
        entry.Item.HitPoints = 7;
        entry.Item.TryGetComp<CompQuality>().SetQuality(QualityCategory.Legendary, ArtGenerationContext.Outsider);
        entry.Item.WornByCorpse = true;
        Expect(draft.EntryFor(shirt)!.State == ApparelState.Changed && draft.HasChanges, "the edit is no change");
        Expect(worn.Stuff == stuff && worn.HitPoints == worn.MaxHitPoints && !worn.WornByCorpse,
            "the edit reached the worn piece");

        entry.Item.SetStuffDirect(stuff);
        entry.Item.HitPoints = worn.HitPoints;
        entry.Item.TryGetComp<CompQuality>().SetQuality(QualityCategory.Normal, ArtGenerationContext.Outsider);
        entry.Item.WornByCorpse = false;
        Expect(!draft.HasChanges, "editing back is still a change");

        entry.Item.SetStuffDirect(other);
        entry.Item.HitPoints = 7;
        entry.Item.TryGetComp<CompQuality>().SetQuality(QualityCategory.Legendary, ArtGenerationContext.Outsider);
        entry.Item.WornByCorpse = true;
        // What happens to the worn piece meanwhile stays, where nothing was edited.
        worn.TryGetComp<CompColorable>()?.SetColor(Color.red);
        draft.Apply();

        Expect(pawn.apparel.WornApparel.Contains(worn), "the changed piece was replaced instead of changed");
        Expect(worn.Stuff == other && worn.HitPoints == 7 && worn.WornByCorpse, "the edits were not written");
        Expect(worn.TryGetQuality(out var quality) && quality == QualityCategory.Legendary, "the quality was not");
        // The stored color: what a tainted piece draws is muddied.
        Expect(worn.TryGetComp<CompColorable>() is not { } colored || colored.Color == Color.red,
            "a color that was not edited was overwritten");
    }

    private static void Applies()
    {
        var pawn = Dressed("apparel3", out var shirt, out var a, out var c, out var pants);
        var oldShirt = pawn.apparel.WornApparel.First(w => w.def == shirt);
        var oldPants = pawn.apparel.WornApparel.First(w => w.def == pants);
        var draft = new ApparelDraft(pawn);

        draft.Toggle(a);
        var added = draft.Toggle(c);
        draft.Toggle(pants);
        draft.Apply();

        var worn = pawn.apparel.WornApparel;
        Expect(worn.Count == 1 && worn[0] == added.Item,
            $"the pawn wears {string.Join(", ", worn.Select(w => w.def.defName))}, expected only {c.defName}");
        Expect(oldShirt.Destroyed && oldPants.Destroyed, "what was removed was not destroyed");
    }

    private static void Issues()
    {
        var pawn = Dressed("apparel4", out var shirt, out var a, out var c, out _);
        pawn.apparel.Lock(pawn.apparel.WornApparel.First(w => w.def == shirt));
        var draft = new ApparelDraft(pawn);
        Expect(draft.Issues().Count == 0, "a draft without changes has issues");

        draft.Toggle(a);
        Expect(draft.Issues().Any(i => i.Row?.Def == shirt), "taking off a locked piece is no issue");
        draft.Toggle(c);
        Expect(draft.Issues().Any(i => i.Row?.Def == a), "an overridden addition is no issue");
        Expect(draft.Replaced(a).Single().Def == c, "A would not replace C");
    }

    // The window is drawn by hand, in the state the flags set: the tests cannot click through it.
    private static void Draws()
    {
        var pawn = Dressed("apparel5", out var shirt, out var a, out var c, out var pants);
        pawn.apparel.Lock(pawn.apparel.WornApparel.First(w => w.def == shirt));
        var errors = Errors.Count;
        var e = Event.current;
        var saved = e.type;
        // A window of its own for each state: a tree is built once a frame.
        foreach (var open in new[] { false, true })
        {
            var window = new Window_ApparelPicker(pawn, new Context());
            var draft = (ApparelDraft)Field("_draft").GetValue(window)!;
            draft.Toggle(a);
            draft.Toggle(c);
            draft.Toggle(pants);
            try
            {
                window.PreOpen();
                Field("_filtersOpen").SetValue(window, open);
                Field("_issuesOpen").SetValue(window, open);
                Field("_selected").SetValue(window, open ? draft.EntryFor(c) : null);
                e.type = EventType.Repaint;
                window.DoWindowContents(new Rect(Vector2.zero, window.InitialSize));
                // Set as the issues button is painted.
                Expect(((Rect)Field("_issuesButton").GetValue(window)!).width > 0f, "the window was not painted");
            }
            finally
            {
                e.type = saved;
                window.PostClose();
            }
        }

        Expect(Errors.Count == errors, "drawing the window logged errors");

        static FieldInfo Field(string name)
        {
            return typeof(Window_ApparelPicker).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
        }
    }

    private sealed class Context : IEditorContext
    {
        public Window Window => null!;

        public void Navigate(object to)
        {
        }
    }
}
