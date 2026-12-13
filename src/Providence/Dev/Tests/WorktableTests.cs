using RimWorld;
using Verse;
using static Providence.Tests.TestFixture;

namespace Providence.Tests;

/// <summary>Dropping what a bill takes next to its table.</summary>
internal static class WorktableTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("worktable", "a bill's ingredients are dropped by its table", Drop);
        yield return new TestCase("worktable", "a meal asks for a meat and a vegetable, in nutrition", Meal);
    }

    /// <summary>A table on the map with one bill of the recipe; the caller destroys it.</summary>
    private static (Building_WorkTable Table, Bill Bill) Table(string def, string recipe)
    {
        var map = Find.CurrentMap;
        var thingDef = DefDatabase<ThingDef>.GetNamed(def);
        var table = (Building_WorkTable)ThingMaker.MakeThing(thingDef,
            thingDef.MadeFromStuff ? ThingDefOf.WoodLog : null);
        table.SetFaction(Faction.OfPlayer);
        GenPlace.TryPlaceThing(table, map.Center, map, ThingPlaceMode.Near);
        var bill = DefDatabase<RecipeDef>.GetNamed(recipe).MakeNewBill();
        table.BillStack.AddBill(bill);
        return (table, bill);
    }

    private static int OnMap(ThingDef def)
    {
        return Find.CurrentMap.listerThings.ThingsOfDef(def).Sum(t => t.stackCount);
    }

    private static void Drop()
    {
        var (table, bill) = Table("TableSculpting", "Make_SculptureSmall");
        try
        {
            var slots = BillIngredients.Slots(bill);
            Expect(slots.Count == 1 && slots[0].Options.Count > 1, "a sculpture has no choice of material");
            var def = slots[0].Options[0];
            var count = BillIngredients.Count(bill, slots[0], def);
            var before = OnMap(def);
            BillIngredients.Drop(table, bill, [def]);
            Expect(OnMap(def) - before == count, $"{OnMap(def) - before} {def.label} dropped, expected {count}");

            // What the filter turns off is not offered.
            bill.ingredientFilter.SetAllow(def, false);
            Expect(!BillIngredients.Slots(bill)[0].Options.Contains(def), "a disallowed item is offered");

            var general = TabWorker.For(table).First(t => t.Id == "general");
            var before2 = Errors.Count;
            Expect(SectionTests.Build(table, general) > 0, "the table's tab drew nothing");
            Expect(Errors.Count == before2, "the table's tab logged errors");
        }
        finally
        {
            table.Destroy();
        }
    }

    private static void Meal()
    {
        var (table, bill) = Table("FueledStove", "CookMealFine");
        try
        {
            var slots = BillIngredients.Slots(bill);
            Expect(slots.Count == 2, $"{slots.Count} ingredients for a fine meal");
            foreach (var slot in slots)
            {
                Expect(slot.Options.Count > 1, $"no choice for {slot.Label}");
                var def = slot.Options[0];
                var nutrition = BillIngredients.Count(bill, slot, def) * def.GetStatValueAbstract(StatDefOf.Nutrition);
                Expect(nutrition >= slot.Ingredient.GetBaseCount() - 0.001f,
                    $"{nutrition} nutrition of {def.label} for {slot.Ingredient.GetBaseCount()}");
            }
        }
        finally
        {
            table.Destroy();
        }
    }
}
