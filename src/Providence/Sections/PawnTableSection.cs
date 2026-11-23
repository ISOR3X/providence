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
///     A sortable, searchable table of pawns, each with a View button that navigates to it. Subclasses say which pawns
///     belong to the object being shown.
///     <para>
///         The pawns are collected again only every couple of seconds (the world can hold thousands of them), and the
///         same list is given to the table in between, so it keeps its sorting.
///     </para>
/// </summary>
public abstract class PawnTableSection<T>(string label, SectionCategory cat) : SectionWorker<T>(label, cat)
    where T : class
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;
    private const int RefreshFrames = 120;

    private int _collectedAt = int.MinValue;
    private List<Pawn> _pawns = [];
    private string _query = "";
    private readonly TextFilter<Pawn> _filter = new(p => p.LabelShortCap);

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
            b2.Table(_filter.Get(_pawns, _query), GetColumns(ctx), RowHeight, p => p.ThingID,
                onRowHover: (r, p) => TooltipHandler.TipRegion(r, p.GetTooltip()),
                style: TableMaxRows(RowsVisible, RowHeight));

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
            TableColumns.PawnPreview<Pawn>("", p => p, ctx),
            TableColumn<Pawn>.Text("Name", p => p.LabelShortCap, TableColumnWidth.Fill(3f), sortable: true),
            TableColumn<Pawn>.Text("Kind", p => p.kindDef?.LabelCap ?? "", TableColumnWidth.Fill(3f),
                ColoredText.SubtleGrayColor, sortable: true)
        ];

        if (ShowFactionColumn)
            columns.Add(TableColumns.FactionIcon<Pawn>("Faction", p => p.Faction, TableColumnWidth.Fixed(120f),
                allegiance: true));

        columns.Add(TableColumn<Pawn>.Text("Where", Location, TableColumnWidth.Fixed(120f),
            ColoredText.SubtleGrayColor, align: TableCellAlign.Center, sortable: true));
        columns.Add(TableColumns.ViewButton<Pawn>(ctx, p => p));
        return columns;
    }

    private static string Location(Pawn p)
    {
        if (p.Dead) return "Dead";
        if (p.MapHeld != null) return "On a map";
        return p.IsCaravanMember() ? "Caravan" : "World";
    }
}



