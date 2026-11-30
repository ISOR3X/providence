using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>The direct apparel picker's session: changes the pawn at once, and can put it all back.</summary>
internal static class ApparelSessionTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("apparel", "a session changes the pawn at once and reverts it", Reverts);
        yield return new TestCase("apparel", "keeping a session destroys what was taken off", Keeps);
        yield return new TestCase("apparel", "the direct picker draws, and closing it reverts", Draws,
            NeedsPaint: true);
    }

    private static Pawn Dressed(string name, out ThingDef shirt, out ThingDef other, out ThingDef pants)
    {
        var pawn = SaveAndLoad(Colonist, name, Dir);
        pawn.apparel.DestroyAll();
        shirt = ThingDef.Named("Apparel_BasicShirt");
        other = ThingDef.Named("Apparel_CollarShirt");
        pants = ThingDef.Named("Apparel_Pants");
        foreach (var def in new[] { shirt, pants })
            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def)), false);
        return pawn;
    }

    private static string Wears(Pawn pawn)
    {
        return string.Join(",", pawn.apparel.WornApparel.Select(a => a.def.defName).OrderBy(n => n));
    }

    private static void Reverts()
    {
        var pawn = Dressed("session1", out var shirt, out var other, out var pants);
        var worn = pawn.apparel.WornApparel.ToList();
        var oldShirt = worn.First(a => a.def == shirt);
        var oldPants = worn.First(a => a.def == pants);
        oldShirt.HitPoints = oldShirt.MaxHitPoints;
        pawn.apparel.Lock(oldShirt);
        var stuff = oldPants.Stuff;
        var session = new ApparelSession(pawn);
        Expect(session.Issues().Count == 0, "a new session has issues");

        var added = session.Toggle(other);
        Expect(Wears(pawn) == "Apparel_CollarShirt,Apparel_Pants", $"after the other shirt: {Wears(pawn)}");
        Expect(session.Issues().Any(i => i.Row == oldShirt), "taking off a locked piece is no issue");
        Expect(session.PieceOf(shirt) == oldShirt, "the shirt taken off is not held on to");

        Expect(session.Toggle(shirt) == oldShirt && pawn.apparel.IsLocked(oldShirt),
            "the shirt did not come back as it was");
        Expect(session.Toggle(other) == added, "the added piece was made again");

        oldShirt.HitPoints = 5;
        oldPants.SetStuffDirect(GenStuff.AllowedStuffsFor(pants).First(s => s != stuff));
        oldPants.WornByCorpse = true;
        session.TakeOff(oldPants);
        session.Revert();

        Expect(pawn.apparel.WornApparel.Count == 2 && worn.All(a => pawn.apparel.Contains(a)),
            $"after reverting the pawn wears {Wears(pawn)}");
        Expect(oldShirt.HitPoints == oldShirt.MaxHitPoints && oldPants.Stuff == stuff && !oldPants.WornByCorpse,
            "the edits were not taken back");
        Expect(pawn.apparel.IsLocked(oldShirt) && !pawn.apparel.IsLocked(oldPants), "the locks were not put back");
        Expect(added.Destroyed && !oldShirt.Destroyed, "the added piece was not discarded");
    }

    private static void Keeps()
    {
        var pawn = Dressed("session2", out var shirt, out var other, out var pants);
        var oldShirt = pawn.apparel.WornApparel.First(a => a.def == shirt);
        var oldPants = pawn.apparel.WornApparel.First(a => a.def == pants);
        var session = new ApparelSession(pawn);

        var added = session.Toggle(other);
        session.TakeOff(oldPants);
        session.Keep();

        Expect(Wears(pawn) == "Apparel_CollarShirt", $"the pawn wears {Wears(pawn)}");
        Expect(!added.Destroyed && oldShirt.Destroyed && oldPants.Destroyed, "the wrong pieces were destroyed");
    }

    private static void Draws()
    {
        var pawn = Dressed("session3", out _, out var other, out _);
        var errors = Errors.Count;
        var e = Event.current;
        var saved = e.type;
        var window = new Window_ApparelPickerDirect(pawn, new Context());
        try
        {
            window.PreOpen();
            var session = (ApparelSession)Field("_session").GetValue(window)!;
            Field("_selected").SetValue(window, session.Toggle(other));
            Field("_issuesOpen").SetValue(window, true);
            Field("_filtersOpen").SetValue(window, true);
            e.type = EventType.Repaint;
            window.DoWindowContents(new Rect(Vector2.zero, window.InitialSize));
        }
        finally
        {
            e.type = saved;
            // Closed without Done, so the pawn gets its own shirt back.
            window.PostClose();
        }

        Expect(Errors.Count == errors, "drawing the window logged errors");
        Expect(Wears(pawn) == "Apparel_BasicShirt,Apparel_Pants", $"closing left the pawn wearing {Wears(pawn)}");

        static FieldInfo Field(string name)
        {
            return typeof(Window_ApparelPickerDirect).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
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
