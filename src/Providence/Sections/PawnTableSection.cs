using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A sortable, searchable table of pawns, each with a View button that navigates to it. Subclasses say which pawns
///     belong to the object being shown.
///     <para>
///         The pawns are collected again only every couple of seconds (the world can hold thousands of them), and the
///         same list is given to the table in between, so it keeps its sorting.
///     </para>
/// </summary>
public abstract class PawnTableSection<T>(string label) : SectionWorker<T>(label, SectionCategory.Links)
    where T : class
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;
    private const int RefreshFrames = 120;

    private int _collectedAt = int.MinValue;
    private List<Pawn> _pawns = [];
    private string _query = "";

    // Weak, like the editor's own target: a static section must not keep a finished game's world alive.
    private System.WeakReference<object>? _source;

    protected virtual bool ShowFactionColumn => true;

    protected abstract IEnumerable<Pawn> Pawns(T source);

    public override void DrawSectionContents(UIBranch b, T t, IEditorContext ctx)
    {
        if (_source == null || !_source.TryGetTarget(out var last) || !ReferenceEquals(last, t) ||
            Time.frameCount - _collectedAt >= RefreshFrames)
        {
            _source = new System.WeakReference<object>(t);
            _collectedAt = Time.frameCount;
            _pawns = [.. Pawns(t)];
        }

        b.Div(b2 =>
        {
            b2.Table(_pawns, GetColumns(ctx), RowHeight, RowsVisible, p => p.ThingID,
                sortable: true, searchText: p => p.LabelShortCap, filter: _query,
                onRowHover: (r, p) => TooltipHandler.TipRegion(r, p.GetTooltip()));

            b2.Div(row =>
            {
                row.Text($"{_pawns.Count} pawns".Colorize(ColoredText.SubtleGrayColor));
                row.Input(_query, v => _query = v, placeholder: "Search",
                    style: Box().Width(180f).MarginLeft(Dimension.Auto()));
            }, style: Row(GenUI.GapTiny).ItemsCenter().WidthFull());
        }, style: Column(GenUI.GapTiny));
    }

    private IReadOnlyList<TableColumn<Pawn>> GetColumns(IEditorContext ctx)
    {
        List<TableColumn<Pawn>> columns =
        [
            new("", (cell, p) => cell.PawnPortrait(p,
                    cameraOffset: p.RaceProps.Humanlike ? new Vector3(0f, 0f, 0.35f) : default,
                    zoom: p.RaceProps.Humanlike ? 2f : 1f, renderHeadgear: false,
                    style: Box().Size(RowHeight - 2f, RowHeight - 2f)))
                { Width = TableColumnWidth.Fixed(36f), Align = TableCellAlign.Center },
            TableColumn<Pawn>.Text("Name", p => p.LabelShortCap, TableColumnWidth.Fill(3f)),
            TableColumn<Pawn>.Text("Kind", p => p.kindDef?.LabelCap ?? "", TableColumnWidth.Fill(2f),
                ColoredText.SubtleGrayColor),
            new("Age", (cell, p) => cell.Text(p.ageTracker?.AgeBiologicalYears.ToString() ?? ""))
            {
                Width = TableColumnWidth.Fixed(60f),
                Align = TableCellAlign.Center,
                Sort = TableColumn<Pawn>.By(p => p.ageTracker?.AgeBiologicalYears ?? 0)
            }
        ];

        if (ShowFactionColumn)
            columns.Add(new("Faction", (cell, p) =>
            {
                var icon = Widgets.PlaceholderIconTex;
                var color = Color.white;
                if (p.Faction is { } faction)
                {
                    icon = faction.def.FactionIcon;
                    color = faction.AllegianceColor;
                }
                cell.Icon(icon, color);
            })
            {
                Align = TableCellAlign.Center,
                OnCellHover = (r, p) =>
                {
                    if (p.Faction is { } faction) TooltipHandler.TipRegion(r, faction.Name);
                }
            });

        columns.Add(TableColumn<Pawn>.Text("Where", Location, TableColumnWidth.Fixed(80f),
            ColoredText.SubtleGrayColor));
        columns.Add(new TableColumn<Pawn>("", (cell, p) => cell.Button("View", variant: ComponentVariant.Soft,
                size: ComponentSize.Small, onClick: _ => ctx.Navigate(p), id: "view"))
            { Width = TableColumnWidth.Fixed(64f) });
        return columns;
    }

    private static string Location(Pawn p)
    {
        if (p.Dead) return "Dead";
        if (p.MapHeld != null) return "On a map";
        return p.IsCaravanMember() ? "Caravan" : "World";
    }
}

public class WorldSection_Pawns() : PawnTableSection<World>("World pawns")
{
    protected override IEnumerable<Pawn> Pawns(World w)
    {
        return w.worldPawns.AllPawnsAliveOrDead;
    }
}

/// <summary>Every pawn of the faction, wherever it is: on a map, in a caravan or among the world pawns.</summary>
public class FactionSection_Pawns() : PawnTableSection<Faction>("Pawns")
{
    protected override bool ShowFactionColumn => false;

    protected override IEnumerable<Pawn> Pawns(Faction f)
    {
        return PawnsFinder.All_AliveOrDead.Where(p => p.Faction == f);
    }
}