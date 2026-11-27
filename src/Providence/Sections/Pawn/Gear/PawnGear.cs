using Providence.Components;
using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     The Add buttons under a pawn's inventory, equipment and apparel: each opens a table of the defs that fit, and
///     what is picked there is given to the pawn.
/// </summary>
internal static class PawnGear
{
    public static void OpenApparel(Pawn pawn, IEditorContext ctx)
    {
        ItemPicker.Open(ctx, "Add apparel",
            DefDatabase<ThingDef>.AllDefs.Where(d => d.IsApparel &&
                                                     d.apparel.developmentalStageFilter.Has(pawn.DevelopmentalStage) &&
                                                     ApparelUtility.HasPartsToWear(pawn, d)),
            [
                new RowFilter_Property<ThingDef>("Layer",
                    d => d.apparel.layers.Select(l => l.LabelCap.ToString())),
                new RowFilter_Property<ThingDef>("Covers",
                    d => d.apparel.bodyPartGroups.Select(g => g.LabelCap.ToString())),
                new RowFilter_StuffCategory(),
                new RowFilter_Wearable(pawn)
            ],
            thing => pawn.apparel.Wear((Apparel)thing, false));
    }

    public static void OpenEquipment(Pawn pawn, IEditorContext ctx)
    {
        ItemPicker.Open(ctx, "Add equipment", DefDatabase<ThingDef>.AllDefs.Where(d => d.IsWeapon),
            [
                new RowFilter_Property<ThingDef>("Kind",
                    d => d.IsRangedWeapon ? "Ranged" : d.IsMeleeWeapon ? "Melee" : null)
            ],
            thing =>
            {
                if (pawn.equipment.Primary is { } old) pawn.equipment.DestroyEquipment(old);
                pawn.equipment.AddEquipment((ThingWithComps)thing);
            });
    }

    public static void OpenInventory(Pawn pawn, IEditorContext ctx)
    {
        ItemPicker.Open(ctx, "Add to inventory",
            DefDatabase<ThingDef>.AllDefs.Where(d => d.category == ThingCategory.Item && !d.IsCorpse && d.EverHaulable),
            [
                new RowFilter_Property<ThingDef>("Category",
                    d => d.thingCategories?.Select(c => c.LabelCap.ToString()))
            ],
            thing => pawn.inventory.TryAddItemNotForSale(thing));
    }
}
