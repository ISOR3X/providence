using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     What one run of a bill takes, and putting that next to the bill's table: for each ingredient of the recipe an item
///     is picked out of those the bill's filter allows, and as much of it as the recipe asks is spawned.
/// </summary>
public static class BillIngredients
{
    /// <summary>The ingredients of a bill, each with what it can be made of.</summary>
    public static List<Slot> Slots(Bill bill)
    {
        return [.. bill.recipe.ingredients.Select(i => new Slot(i, Options(bill, i)))];
    }

    // As Bill.IsFixedOrAllowedIngredient has it, for the one ingredient: a fixed one is taken whatever the filters say.
    // By name, and the first is the one picked to begin with.
    private static List<ThingDef> Options(Bill bill, IngredientCount ingredient)
    {
        var recipe = bill.recipe;
        return
        [
            .. ingredient.filter.AllowedThingDefs
                .Where(d => ingredient.IsFixedIngredient ||
                            (recipe.fixedIngredientFilter.Allows(d) && bill.ingredientFilter.Allows(d)))
                // A corpse is a pawn, not something that can be made new; what is worth nothing to the recipe
                // (no nutrition, say) never adds up to the amount.
                .Where(d => d.category == ThingCategory.Item && !d.IsCorpse &&
                            recipe.IngredientValueGetter.ValuePerUnitOf(d) > 0f)
                .OrderBy(d => d.label)
        ];
    }

    /// <summary>How many of <paramref name="def" /> one run of the bill takes for the ingredient.</summary>
    public static int Count(Bill bill, Slot slot, ThingDef def)
    {
        return slot.Ingredient.CountRequiredOfFor(def, bill.recipe, bill);
    }

    /// <summary>
    ///     Spawns the picked items, in as many stacks as that takes, on the ground around the table's interaction cell.
    ///     A message says what was put down.
    /// </summary>
    /// <param name="picks">The item of each of <see cref="Slots" />, in their order.</param>
    public static void Drop(Thing table, Bill bill, IReadOnlyList<ThingDef> picks)
    {
        var map = table.Map;
        var cell = table.def.hasInteractionCell ? table.InteractionCell : table.Position;
        var slots = Slots(bill);
        List<Thing> placed = [];
        List<string> parts = [];
        var lost = 0;

        for (var i = 0; i < slots.Count; i++)
        {
            var def = picks[i];
            var count = Count(bill, slots[i], def);
            parts.Add($"{count} {def.label}");

            var stuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
            for (var left = count; left > 0;)
            {
                var thing = ThingMaker.MakeThing(def, stuff);
                thing.stackCount = Math.Min(left, def.stackLimit);
                left -= thing.stackCount;

                if (GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near, out var result))
                {
                    placed.Add(result);
                }
                else
                {
                    lost += thing.stackCount;
                    thing.Destroy();
                }
            }
        }

        var message = $"Dropped by the {table.LabelShort}: {parts.ToCommaList()}.";
        if (lost > 0) message += $" {lost} had no room.";
        Messages.Message(message, new LookTargets(placed), MessageTypeDefOf.TaskCompletion, false);
    }

    public sealed record Slot(IngredientCount Ingredient, List<ThingDef> Options)
    {
        /// <summary>What the recipe calls the ingredient.</summary>
        public string Label => Ingredient.filter.Summary.CapitalizeFirst();
    }
}
