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
///     The resources of the map as the readout at the top left counts them (what is stored, fresh and in sight), with a
///     button to add more (see <see cref="ItemPlacement" />).
/// </summary>
public class MapSection_Resources() : SectionWorker<Map>("Resources", SectionCategory.General)
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;
    private const int RefreshFrames = 120;
    private const int MaxAmount = 10000;

    private int _collectedAt;
    private List<ThingDef> _resources = [];

    // Weak, like the editor's own target: a static section must not keep a finished game's map alive.
    private System.WeakReference<Map>? _source;

    public override int Order => 40;

    public override void DrawSectionContents(UIBranch b, Map map, IEditorContext ctx)
    {
        // The same list for a while, so the table keeps its sorting.
        if (_source == null || !_source.TryGetTarget(out var last) || !ReferenceEquals(last, map) ||
            Time.frameCount - _collectedAt >= RefreshFrames)
        {
            _source = new System.WeakReference<Map>(map);
            _collectedAt = Time.frameCount;
            _resources =
            [
                .. map.resourceCounter.AllCountedAmounts
                    .Where(pair => pair.Value > 0 || pair.Key.resourceReadoutAlwaysShow).Select(pair => pair.Key)
            ];
        }

        b.Div(b2 =>
        {
            if (_resources.Count == 0) b2.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
            else
                b2.Table(_resources, GetColumns(map), RowHeight, def => def.defName,
                    rowTooltip: def => def.description,
                    style: TableMaxRows(RowsVisible, RowHeight));

            b2.Button("Add resource", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenAdd(map, ctx), style: Box().SelfStart());
        }, style: Column(GenUI.GapSmall));
    }

    private static IReadOnlyList<TableColumn<ThingDef>> GetColumns(Map map)
    {
        return
        [
            TableColumns.DrawnIcon<ThingDef>(ItemPicker.DrawDefIcon),
            TableColumns.DefLabel<ThingDef>("Resource", TableColumnWidth.Fill(3f)),
            new TableColumn<ThingDef>("Count",
                (cell, def) => cell.Text(map.resourceCounter.GetCount(def).ToString()))
            {
                Width = TableColumnWidth.Fixed(80f),
                Sort = (x, y) => map.resourceCounter.GetCount(x).CompareTo(map.resourceCounter.GetCount(y))
            },
            TableColumns.InfoButton<ThingDef>(def => new Dialog_InfoCard(def))
        ];
    }

    private void OpenAdd(Map map, IEditorContext ctx)
    {
        // Only what the table counts, so that what is added shows up in it.
        ItemPicker.OpenWithAmount(ctx, "Add resource",
            DefDatabase<ThingDef>.AllDefs.Where(d => d.category == ThingCategory.Item && d.CountAsResource &&
                                                     d.PlayerAcquirable),
            [
                new RowFilter_Property<ThingDef>("Category",
                    d => d.thingCategories?.Select(c => c.LabelCap.ToString()))
            ],
            MaxAmount,
            (thing, amount) =>
            {
                // The game goes on behind the picker, so the map may be gone by now.
                if (!Find.Maps.Contains(map)) return;
                var label = thing.def.label;
                Report(label, ItemPlacement.Add(map, thing, amount));
                _source = null; // Collected anew at the next draw.
            });
    }

    private static void Report(string label, ItemPlacement.Result result)
    {
        List<string> parts = [];
        if (result.Stored > 0) parts.Add($"{result.Stored} stored");
        if (result.Dropped > 0) parts.Add($"{result.Dropped} dropped near {result.DroppedNear}");
        if (result.Lost > 0) parts.Add($"{result.Lost} had no room");

        // A click on the message jumps to the items, to those dropped first as they are the ones left to deal with.
        Messages.Message($"{label.CapitalizeFirst()}: {string.Join(", ", parts)}.",
            new LookTargets(new[] { result.DroppedAt, result.StoredAt }.OfType<Thing>()),
            MessageTypeDefOf.TaskCompletion, false);
    }
}
