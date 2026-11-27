using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The places on the world map (settlements, quest sites, camps...), each of which can be jumped to or removed.
///     <para>
///         As in <see cref="PawnTableSection{T}" />, they are collected again only every couple of seconds (there can be
///         hundreds), and the same list is given to the table in between, so it keeps its sorting.
///     </para>
/// </summary>
public class WorldSection_Sites() : SectionWorker<World>("Settlements and sites", SectionCategory.General)
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;
    private const int RefreshFrames = 120;

    private int _collectedAt;
    private List<WorldObject> _sites = [];
    private string _query = "";
    private readonly TextFilter<WorldObject> _filter = new(CrumbInfo.Label);

    // Weak, like the editor's own target: a static section must not keep a finished game's world alive.
    private System.WeakReference<World>? _source;

    public override int Order => 10;

    public override void DrawSectionContents(UIBranch b, World w, IEditorContext ctx)
    {
        if (_source == null || !_source.TryGetTarget(out var last) || !ReferenceEquals(last, w) ||
            Time.frameCount - _collectedAt >= RefreshFrames)
        {
            _source = new System.WeakReference<World>(w);
            _collectedAt = Time.frameCount;
            _sites = [.. w.worldObjects.AllWorldObjects.Where(IsPlace)];
        }

        b.Div(b2 =>
        {
            b2.Table(_filter.Get(_sites, _query), GetColumns(ctx), RowHeight, o => o.GetUniqueLoadID(),
                rowTooltip: Tooltip,
                style: TableMaxRows(RowsVisible, RowHeight));

            b2.Div(row =>
            {
                row.Text($"{_sites.Count} places".Colorize(ColoredText.SubtleGrayColor));
                row.Input(_query, v => _query = v, placeholder: "Search",
                    style: Box().Width(180f).MarginLeft(Dimension.Auto()));
            }, style: Row(GenUI.GapTiny).ItemsCenter().WidthFull());
        }, style: Column(GenUI.GapTiny));
    }

    // Left out: what is on the move, the route planner's markers, and pocket maps, which are not on the world map.
    private static bool IsPlace(WorldObject o)
    {
        return o is not (Caravan or TravellingTransporters or RoutePlannerWaypoint or PocketMapParent);
    }

    private IReadOnlyList<TableColumn<WorldObject>> GetColumns(IEditorContext ctx)
    {
        return
        [
            // Some invisible world objects have no icon colour to give (see CrumbInfo).
            TableColumns.Icon<WorldObject>(o => o.ExpandingIcon,
                o => o.Material != null ? o.ExpandingIconColor : Color.white, 36f, ComponentSize.Large),
            TableColumn<WorldObject>.Text("Name", CrumbInfo.Label, TableColumnWidth.Fill(3f),
                comparison: StringComparison.CurrentCultureIgnoreCase, sortable: true),
            TableColumn<WorldObject>.Text("Type", o => CrumbInfo.Label(o.def), TableColumnWidth.Fill(2f),
                ColoredText.SubtleGrayColor, sortable: true),
            TableColumns.FactionIcon<WorldObject>("Faction", o => o.Faction, TableColumnWidth.Fixed(80f),
                allegiance: true),
            new TableColumn<WorldObject>("", (cell, o) =>
            {
                if (o is MapParent { HasMap: true } parent)
                    cell.Button("Map", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                        onClick: _ => ctx.Navigate(parent.Map), id: "map");
            })
            {
                Width = TableColumnWidth.Fixed(56f)
            },
            new TableColumn<WorldObject>("", (cell, o) => cell.Button("Jump", variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, onClick: _ => CameraJumper.TryJumpAndSelect(o), id: "jump")
                .Tooltip(() => "Show on the world map"))
            {
                Width = TableColumnWidth.Fixed(56f)
            },
            new TableColumn<WorldObject>("", (cell, o) => cell.Button("×", variant: ComponentVariant.Ghost,
                    size: ComponentSize.Small, disabled: RemoveLockReason(o) != null,
                    onClick: _ => ConfirmRemove(o), id: "remove")
                .Tooltip(() => RemoveLockReason(o) ?? "Remove from the world"))
            {
                Width = TableColumnWidth.Fixed(36f)
            }
        ];
    }

    // Destroying a place with a map would take the map, and whoever is on it, out from under the game.
    private static string? RemoveLockReason(WorldObject o)
    {
        return o is MapParent { HasMap: true } ? "Cannot be removed while it has a map." : null;
    }

    private void ConfirmRemove(WorldObject o)
    {
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            $"Remove {CrumbInfo.Label(o)} from the world? This cannot be undone.", () =>
            {
                // The game goes on behind the dialog, so it may have been removed or entered in the meantime.
                if (o.Destroyed || RemoveLockReason(o) != null) return;
                o.Destroy();
                _source = null; // Collected anew at the next draw.
            }, true));
    }

    private static string Tooltip(WorldObject o)
    {
        return $"{CrumbInfo.Label(o).Colorize(ColoredText.TipSectionTitleColor)}\n\n{o.GetDescription()}";
    }
}
