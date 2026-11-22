using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The Add buttons under a pawn's inventory, equipment and apparel: each opens a table of the defs that fit, and
///     what is picked is made in its default material and given to the pawn.
/// </summary>
internal static class PawnGear
{
    public static void OpenApparel(Pawn pawn, IEditorContext ctx)
    {
        Open(ctx, "Add apparel",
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
        Open(ctx, "Add equipment", DefDatabase<ThingDef>.AllDefs.Where(d => d.IsWeapon),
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
        Open(ctx, "Add to inventory",
            DefDatabase<ThingDef>.AllDefs.Where(d => d.category == ThingCategory.Item && !d.IsCorpse && d.EverHaulable),
            [
                new RowFilter_Property<ThingDef>("Category",
                    d => d.thingCategories?.Select(c => c.LabelCap.ToString()))
            ],
            thing => pawn.inventory.TryAddItemNotForSale(thing));
    }

    private static Thing Make(ThingDef def)
    {
        return ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
    }

    private static void Open(IEditorContext ctx, string title, IEnumerable<ThingDef> defs,
        List<RowFilter<ThingDef>> extraFilters, Action<Thing> give)
    {
        // The thing that would be given for the selected def. It is made once per selection, so what is edited in the
        // details is what gets given.
        Thing? draft = null;

        Thing Draft(ThingDef def)
        {
            return draft?.def == def ? draft : draft = Make(def);
        }

        List<RowFilter<ThingDef>> filters =
        [
            new RowFilter_DefContentSource<ThingDef>(),
            new RowFilter_Property<ThingDef>("Tech level", d => d.techLevel.ToString().ReadableCamelCase()),
            .. extraFilters
        ];

        Find.WindowStack.Add(new Window_Table<ThingDef>(
            [.. defs.OrderBy(d => d.label)],
            [
                new TableColumn<ThingDef>("", (cell, def) => cell.Div(
                        draw: r => DrawDefIcon(r, def), style: Box().Size(GenUI.SmallIconSize, GenUI.SmallIconSize)))
                    { Width = TableColumnWidth.Fixed(36f) },
                TableColumn<ThingDef>.Text("Label", def => CrumbInfo.Label(def), TableColumnWidth.Fill(3f),
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<ThingDef>.Text("Tech level", def => def.techLevel.ToString().ReadableCamelCase()),
                TableColumn<ThingDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    color: ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            title,
            filters,
            CrumbInfo.Label,
            detailsSlot: (b, _, selected) => b.Div(row =>
            {
                if (selected == null)
                    b.Text("No item selected", Box().TextColor(ColoredText.SubtleGrayColor).Anchor(TextAnchor.MiddleCenter).WidthFull().HeightFull());
                else ThingPanel.Draw(row, Draft(selected), ctx);
            }, style: Column(GenUI.GapTiny).MinHeight(
                (StandardComponentSize.ButtonHeight_Default + GenUI.GapTiny) * 3 - GenUI.GapTiny)),
            onRowHover: (r, def) => UIUtility.DefIconPreview(r, def, StuffColor(def), 0.6f),
            onApply: def =>
            {
                var made = Draft(def);
                draft = null;
                give(made);
            },
            closeOnApply: true));
    }

    private static void DrawDefIcon(Rect r, ThingDef def)
    {
        using (new GUIColor(StuffColor(def)))
        {
            Widgets.DefIcon(r, def);
        }
    }

    private static Color StuffColor(ThingDef def)
    {
        if (def.colorGenerator != null) return def.colorGenerator.ExemplaryColor;
        return def.MadeFromStuff ? GenStuff.DefaultStuffFor(def)?.stuffProps.color ?? Color.white : Color.white;
    }
}
