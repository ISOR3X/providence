using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A table of item defs to add one of: the selected one is made in its default material and edited under the table
///     (see <see cref="ThingPanel" />) before it is handed over.
/// </summary>
internal static class ItemPicker
{
    /// <summary>Picks one thing, as it was edited: its stack count included.</summary>
    public static void Open(IEditorContext ctx, string title, IEnumerable<ThingDef> defs,
        List<RowFilter<ThingDef>> extraFilters, Action<Thing> give)
    {
        Open(ctx, title, defs, extraFilters, give, null);
    }

    /// <summary>
    ///     Picks a thing and how many of it, up to <paramref name="maxAmount" />, which may be more than one stack
    ///     holds. The amount takes the place of the stack count; the thing handed over is the example to make them from.
    /// </summary>
    public static void OpenWithAmount(IEditorContext ctx, string title, IEnumerable<ThingDef> defs,
        List<RowFilter<ThingDef>> extraFilters, int maxAmount, Action<Thing, int> give)
    {
        var amount = 1;

        Open(ctx, title, defs, extraFilters, thing => give(thing, amount),
            b => b.LabeledWidget("Amount", b2 => b2.InputNumber(amount, v => amount = v, 1, maxAmount)));
    }

    public static void DrawDefIcon(Rect r, ThingDef def)
    {
        using (new GUIColor(StuffColor(def)))
        {
            Widgets.DefIcon(r, def);
        }
    }

    private static void Open(IEditorContext ctx, string title, IEnumerable<ThingDef> defs,
        List<RowFilter<ThingDef>> extraFilters, Action<Thing> give, Action<UIBranch>? countRow)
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
                TableColumns.DrawnIcon<ThingDef>(DrawDefIcon),
                TableColumns.DefLabel<ThingDef>("Label", TableColumnWidth.Fill(3f)),
                TableColumn<ThingDef>.Text("Tech level", def => def.techLevel.ToString().ReadableCamelCase(),
                    sortable: true),
                TableColumns.Source<ThingDef>(def => def, TableColumnWidth.Fill())
            ],
            ctx.Window,
            title,
            filters,
            CrumbInfo.Label,
            detailsSlot: (b, _, selected) => b.Div(row =>
            {
                if (selected == null)
                    b.Text("No item selected", Box().TextColor(ColoredText.SubtleGrayColor).Anchor(TextAnchor.MiddleCenter).WidthFull().HeightFull());
                else ThingPanel.Draw(row, Draft(selected), ctx, countRow);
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

    private static Thing Make(ThingDef def)
    {
        return ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
    }

    private static Color StuffColor(ThingDef def)
    {
        if (def.colorGenerator != null) return def.colorGenerator.ExemplaryColor;
        return def.MadeFromStuff ? GenStuff.DefaultStuffFor(def)?.stuffProps.color ?? Color.white : Color.white;
    }
}
