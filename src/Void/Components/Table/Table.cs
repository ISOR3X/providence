using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Void.Native;
using static Void.Styles;

namespace Void.Components;

public static partial class ComponentTable
{
    private const float TableHeaderHeight = UIUtility.ButtonHeight;

    // Rows built beyond the ones in view, so a scroll does not show a row being built.
    private const int TableOverscan = 2;

    // Base of every cell: a flex row, so a bare Text is centred vertically and a Button or Icon keeps its size.
    // Cells touch (rows have no gap, so row painting is continuous), hence the padding on the right.
    private static readonly Style TableCellBaseStyle =
        Box().Flex().ItemsCenter().Gap(GenUI.GapSmall).PadLeft(GenUI.GapTiny).PadRight(GenUI.GapSmall);

    private static readonly Style TableRootStyle = Column().WidthFull().Shrink(0f);

    // The header sits outside the scrolling list, so while the list shows a scrollbar the header leaves the same
    // gutter free and the columns line up.
    private static readonly StyleCache<bool> TableHeaderStyles = new(scrolls =>
        Box().Flex().Height(TableHeaderHeight).Shrink(0f).PadRight(scrolls ? Style.ScrollbarGutter : 0f));

    // A list scrolls by default. A table whose rows all fit does not, so it has no empty scrollbar gutter.
    private static readonly Style TableListFitsStyle = Box().OverflowYHidden();

    // A table sized by its caller (a height, or a flex grow): its list takes what the header leaves, instead of the
    // height of its rows. It starts from a zero basis and may shrink: with an automatic basis it would be as tall as
    // its content, all of the rows.
    // Scroll rather than the list's Auto: the header reserves the gutter (see TableHeaderStyles), so the rows must too.
    private static readonly Style TableListFillStyle =
        Box().Height(Dimension.Auto()).Flex1().MinHeight(0f).OverflowYScroll();

    // Fills the header cell; the arrow is drawn over it, so it does not move the label.
    // (Not set, but tried: ItemsCenter() and SelfStretch().)
    // The button's padding is the cell's (a row cell's, GapTiny left and GapSmall right), which keeps a label off the
    // edge of the hover highlight and at the same x as the row text. The negative margins cancel the cell's own
    // padding, so the highlight spans the whole cell and the highlights of neighbouring headers touch.
    private static readonly Style HeaderButtonBase =
        Box().Flex().Padding(0f).PadLeft(GenUI.GapTiny).PadRight(GenUI.GapSmall)
            .MarginLeft(-GenUI.GapTiny).MarginRight(-GenUI.GapSmall).Grow().MinWidth(0f);

    private static readonly Style SortableHeaderStyle = HeaderButtonBase;

    // A header that does not sort is a disabled button, which would grey its label out: it is not disabled content.
    private static readonly Style PlainHeaderStyle = HeaderButtonBase.Merge(Box().TextColor(UnityEngine.Color.white));

    // Cell style per width and column style, made on first use. A column's own `Style` is part of the key by value
    // (styles compare by what they hold), so columns can be built again every frame without leaving a style behind
    // each time.
    // A header cell has the same style as a row cell. Fill columns are sized from a zero basis, so padding is part of
    // the width they get: with different padding the header's columns would drift away from the rows'. The header
    // button cancels the left padding with a negative margin (see SortableHeaderStyle) to keep its highlight padded.
    private static readonly StyleCache<(float px, float grow, Style? style, TableCellAlign? align)> TableCellStyles =
        new(k =>
        {
            var sized = Box().Width(k.grow > 0f ? 0f : k.px).MinWidth(0f).Grow(k.grow)
                .Shrink(k.grow > 0f ? 1f : 0f).Merge(TableCellBaseStyle);

            var style = k.style?.Merge(sized) ?? sized;
            // An explicit alignment wins over the column's own style.
            return k.align is { } align ? Justify(align).Merge(style) : style;
        });

    private static readonly List<string> TableCellIds = [];

    // Header buttons centre their label by default; this moves it to match the column's alignment.
    private static readonly StyleCache<(bool sortable, TableCellAlign? align)> TableHeaderButtonStyles = new(k =>
    {
        var style = k.sortable ? SortableHeaderStyle : PlainHeaderStyle;
        return k.align is { } align ? Justify(align).Merge(style) : style;
    });

    private static Style Justify(TableCellAlign align)
    {
        return align switch
        {
            TableCellAlign.Center => Box().JustifyCenter(),
            TableCellAlign.End => Box().JustifyEnd(),
            _ => Box().JustifyStart()
        };
    }

    // The cell styles of every column, looked up once per table and frame rather than once per cell.
    private static Style[] GetTableCellStyles<TRow>(IReadOnlyList<TableColumn<TRow>> columns)
    {
        var styles = new Style[columns.Count];
        for (var c = 0; c < styles.Length; c++)
        {
            var column = columns[c];
            styles[c] = TableCellStyles.Get((column.Width.Px, column.Width.Grow, column.Style, column.Align));
        }

        return styles;
    }

    // Cells are keyed by column under their row, so a cell keeps its node (and any state) while its row scrolls.
    private static string TableCellId(int column)
    {
        for (var i = TableCellIds.Count; i <= column; i++) TableCellIds.Add("c" + i);
        return TableCellIds[column];
    }

    private static readonly StyleCache<(int rows, float rowHeight)> TableMaxRowsStyles = new(k =>
        Box().MaxHeight(TableHeight(k.rows, k.rowHeight)));

    /// <summary>
    ///     The height of a table of <paramref name="rows" /> rows of <paramref name="rowHeight" />: its header and the
    ///     rows.
    /// </summary>
    public static float TableHeight(int rows, float rowHeight = UIUtility.ButtonHeight)
    {
        return TableHeaderHeight + Components.ListHeight(rows, rowHeight);
    }

    /// <summary>
    ///     A style that keeps a table at most <paramref name="rows" /> rows tall (and its header): a table with fewer rows
    ///     is as tall as they are, one with more scrolls. Cached per size, so it can be asked for every frame. Pass the
    ///     same <paramref name="rowHeight" /> as the table.
    /// </summary>
    public static Style TableMaxRows(int rows, float rowHeight = UIUtility.ButtonHeight)
    {
        return TableMaxRowsStyles.Get((rows, rowHeight));
    }

    /// <summary>
    ///     Everything a table can be given beyond its rows and columns, for the <c>Table</c> overload that takes
    ///     options. Make it with <c>new</c>, never <c>default</c>: the defaults here are initializers.
    /// </summary>
    public readonly struct TableOptions<TRow>()
    {
        public float RowHeight { get; init; } = UIUtility.ButtonHeight;

        /// <summary>
        ///     Identifies a row, so a cell keeps its state while rows are sorted, filtered or scrolled. Unset, a row is
        ///     identified by its position, and state follows the position.
        /// </summary>
        public Func<TRow, string>? RowKey { get; init; }

        /// <summary>
        ///     Lets the headers sort. Unset, headers are inert and rows are drawn in the order given.
        /// </summary>
        public TableSortState<TRow>? Sort { get; init; }

        /// <summary>
        ///     Paints a row (its rect, the row and its index in the rows as shown), called for every row drawn and before
        ///     its cells. The table paints nothing else on a row: no zebra, no hover. <see cref="TableRows" /> has the
        ///     standard parts.
        /// </summary>
        public Action<Rect, TRow, int>? DrawRow { get; init; }

        /// <summary>
        ///     Fires on a left mouse-down on a row, after its cells are drawn and without consuming the event. A control
        ///     in a cell that took the click (a button, an input) keeps it from the row.
        /// </summary>
        public Action<TRow>? OnRowClick { get; init; }

        /// <summary>
        ///     Called every frame the mouse is over a row, for tooltips.
        /// </summary>
        public Action<Rect, TRow>? OnRowHover { get; init; }

        /// <summary>
        ///     Shown below the header when there are no rows. Unset, the list's own text.
        /// </summary>
        public string? EmptyText { get; init; }
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     Table: a header above a <see cref="List{T}" /> of rows, painted the standard way: zebra stripes and
        ///     hover. Like in HTML, a row is a node of its own that the cells are nested in. Every row is a flex row whose
        ///     cells take their width from <see cref="TableColumn{TRow}.Width" />, so header and rows line up.
        ///     Rows have a fixed <paramref name="rowHeight" /> and are virtualized by the list: only those in view exist,
        ///     and they are destroyed when scrolled out, so cells should not carry state that
        ///     <paramref name="rowKey" /> does not identify.
        ///     The headers of columns that can sort (see <see cref="TableColumn{TRow}.SortKey" />) can be clicked, and the
        ///     table keeps the sorting itself. The sorted rows are remembered while <paramref name="rows" /> is the same
        ///     list; to change the rows, pass a new list. To own the sorting, use the overload with
        ///     <see cref="TableOptions{TRow}" />.
        ///     Filtering and selection are the caller's: pass the rows that should show (<see cref="TextFilter{T}" />
        ///     remembers a filtered list), and mark selected rows in <paramref name="drawRow" />, which paints over the
        ///     stripe and under the cells, for a mark of your own (the current value, say).
        ///     <paramref name="onRowClick" /> fires on a mouse-down on a row, and <paramref name="onRowHover" /> every frame
        ///     the mouse is over one, for tooltips.
        ///     The table takes its size from <paramref name="style" />, like any other component. By default it is as tall
        ///     as its rows. Give it <see cref="TableMaxRows" /> to cap that at a number of rows, a <c>Height</c> for a
        ///     fixed size, or <c>Flex1().MinHeight(0f)</c> to take the space a parent has left: the header then takes
        ///     what it needs and the list scrolls in the rest, whatever the number of rows, so it does not change size
        ///     while rows are filtered. A table of very many rows without any of these is as tall as all of them, and
        ///     builds all of them.
        ///     Columns may be built again every frame, to capture what is on screen.
        /// </summary>
        public void Table<TRow>(
            IReadOnlyList<TRow> rows,
            IReadOnlyList<TableColumn<TRow>> columns,
            float rowHeight = UIUtility.ButtonHeight,
            Func<TRow, string>? rowKey = null,
            Action<Rect, TRow>? drawRow = null,
            Action<TRow>? onRowClick = null,
            Action<Rect, TRow>? onRowHover = null,
            string? emptyText = null,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            // One closure for the table, shared by its rows.
            Action<Rect, TRow, int> paint = (r, row, index) =>
            {
                TableRows.PaintBackground(r, index, false);
                drawRow?.Invoke(r, row);
                TableRows.PaintHover(r);
            };

            DrawTable(branch, key, rows, columns, new TableOptions<TRow>
            {
                RowHeight = rowHeight,
                RowKey = rowKey,
                DrawRow = paint,
                OnRowClick = onRowClick,
                OnRowHover = onRowHover,
                EmptyText = emptyText
            }, AnySortable(columns), style);
        }

        /// <summary>
        ///     A table with everything in <paramref name="options" />. It paints nothing on a row except what
        ///     <see cref="TableOptions{TRow}.DrawRow" /> does, and shows <paramref name="rows" /> in the order given
        ///     unless <see cref="TableOptions{TRow}.Sort" /> sorts them. Otherwise as the simple overload.
        /// </summary>
        public void Table<TRow>(
            IReadOnlyList<TRow> rows,
            IReadOnlyList<TableColumn<TRow>> columns,
            TableOptions<TRow> options,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            DrawTable(branch, UIBranch.ResolveKey(id, file, line), rows, columns, options, false, style);
        }
    }

    // A table keeps its own sorting when one of its columns can sort.
    private static bool AnySortable<TRow>(IReadOnlyList<TableColumn<TRow>> columns)
    {
        foreach (var column in columns)
            if (column.IsSortable)
                return true;
        return false;
    }

    // Whether a dimension is a length the layout can resolve on its own, as opposed to automatic or not set.
    private static bool IsDefinite(TaffyDimension? dimension)
    {
        return dimension is { } d && d.Unit is TaffyUnit.Length or TaffyUnit.Percent;
    }

    private static void DrawTable<TRow>(UIBranch branch, string key, IReadOnlyList<TRow> rows,
        IReadOnlyList<TableColumn<TRow>> columns, TableOptions<TRow> options, bool sortInternally, Style? style)
    {
        // A table the caller gives a size (a height, or a flex grow) keeps it: the header takes what it needs and
        // the list the rest. One with only a max height is as tall as its rows, up to that.
        var fills = IsDefinite(style?.height) || style is { flexGrow: > 0f };
        var maxHeight = Components.Pixels(style?.maxHeight);

        branch.Div(table =>
        {
            var sort = options.Sort ??
                       (sortInternally ? table.UpsertState("sort", () => new TableSortState<TRow>()) : null);
            var view = sort?.GetView(rows, columns) ?? rows;

            // A table that fills a space does not know how many rows fit, so it always has room for the scrollbar.
            var scrolls = fills ||
                          maxHeight is { } max && Components.ListHeight(view.Count, options.RowHeight) >
                          max - TableHeaderHeight;

            var cellStyles = GetTableCellStyles(columns);

            table.Div(header =>
                {
                    var sorting = sort?.Sorting;
                    for (var c = 0; c < columns.Count; c++)
                    {
                        var column = columns[c];
                        var info = new TableHeader(column.Header, column.Id, sorting,
                            column.IsSortable ? sort?.Setter : null, column.Align);
                        header.Div(cell => column.DrawHeader(cell, info), style: cellStyles[c], id: TableCellId(c));
                    }
                }, r => Widgets.DrawLineHorizontal(r.x, r.yMax, r.width, PawnTable.BorderColor),
                style: TableHeaderStyles.Get(scrolls));

            var drawRow = options.DrawRow;
            var onRowHover = options.OnRowHover;
            var onRowClick = options.OnRowClick;

            table.List(view, (row, item) =>
                {
                    for (var c = 0; c < columns.Count; c++)
                    {
                        var column = columns[c];
                        row.Div(cell => column.Cell(cell, item),
                            column.OnCellHover is { } hover
                                ? r =>
                                {
                                    if (Mouse.IsOver(r)) hover(r, item);
                                }
                                : null,
                            style: cellStyles[c], id: TableCellId(c));
                    }
                }, options.RowHeight, options.RowKey,
                drawRow: drawRow == null && onRowHover == null
                    ? null
                    : (r, item, index) => DrawTableRow(r, index, item, drawRow, onRowHover),
                drawRowAfter: onRowClick == null ? null : (r, item, _) => DoTableRowClick(r, item, onRowClick),
                emptyText: options.EmptyText ?? "No results available.", overscan: TableOverscan,
                // TODO: Use OverflowAuto?
                style: fills ? TableListFillStyle : scrolls ? null : TableListFitsStyle);
        }, style: style == null ? TableRootStyle : style.Merge(TableRootStyle), id: key);
    }

    /// <summary>
    ///     Reports a click on a row, from after its cells are drawn: a button or input in a cell has taken the event by
    ///     then (it is no longer a mouse-down), and that click is not for the row.
    /// </summary>
    private static void DoTableRowClick<TRow>(Rect r, TRow item, Action<TRow> onRowClick)
    {
        var e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && Mouse.IsOver(r)) onRowClick(item);
    }

    private static void DrawTableRow<TRow>(Rect r, int index, TRow item,
        Action<Rect, TRow, int>? drawRow, Action<Rect, TRow>? onRowHover)
    {
        drawRow?.Invoke(r, item, index);
        if (onRowHover != null && Mouse.IsOver(r)) onRowHover(r, item);
    }
}
