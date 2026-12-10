using Providence.Components;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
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
public abstract class PawnTableSection<T>(string label) : SectionWorker<T>(label)
    where T : class
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 10;
    private const int RefreshFrames = 120;
    private readonly TextFilter<Pawn> _filter = new(p => p.LabelShortCap);

    private int _collectedAt = int.MinValue;
    private List<Pawn> _pawns = [];
    private string _query = "";

    // Weak, like the editor's own target: a static section must not keep a finished game's world alive.
    private System.WeakReference<object>? _source;

    protected virtual bool ShowFactionColumn => true;

    protected abstract IEnumerable<Pawn> Pawns(T source);

    /// <summary>The column that says how each pawn stands: where it is, unless a subclass knows better.</summary>
    protected virtual (string Header, Func<Pawn, string> Text) StatusColumn(T source)
    {
        return ("Where", Location);
    }

    protected override void DrawSectionContents(UIBranch b, T t, IEditorContext ctx)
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
            b2.Table(_filter.Get(_pawns, _query), GetColumns(t, ctx), RowHeight, p => p.ThingID,
                onRowHover: (r, p) => TooltipHandler.TipRegion(r, p.GetTooltip()),
                style: TableMaxRows(RowsVisible, RowHeight));

            b2.Div(row =>
            {
                row.Text($"{_pawns.Count} pawn(s)".Colorize(ColoredText.SubtleGrayColor)).Font(GameFont.Tiny);
                row.Search(_query, v => _query = v).ML(Dimension.Auto());
            }, style: Row(GenUI.GapTiny).ItemsCenter().WFull());
        }, style: Column(GenUI.GapTiny));
    }

    private IReadOnlyList<TableColumn<Pawn>> GetColumns(T source, IEditorContext ctx)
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

        var (header, status) = StatusColumn(source);
        columns.Add(TableColumn<Pawn>.Text(header, status, TableColumnWidth.Fixed(120f),
            ColoredText.SubtleGrayColor, TableCellAlign.Center, sortable: true));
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