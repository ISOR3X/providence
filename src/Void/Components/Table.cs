using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void.Native;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    public enum TableSortDirection
    {
        None,
        Ascending,
        Descending
    }

    private const float TableHeaderHeight = UIUtility.ButtonHeight;
    private static readonly Style TableHeaderTextStyle = Box().Anchor(TextAnchor.MiddleLeft).NoWrap().MinWidth(0f);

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
    // The horizontal padding keeps a start-aligned label off the edge of the button's hover highlight. The negative
    // left margin cancels the header cell's left padding (same as a row cell's), so the highlight starts at the cell's
    // edge and the label still sits at the same x as the row text.
    private static readonly Style SortableHeaderStyle =
        Box().Flex().Padding(0f).PadX(GenUI.GapTiny).MarginLeft(-GenUI.GapTiny).Grow().MinWidth(0f);

    // A header that does not sort is a disabled button, which would grey its label out: it is not disabled content.
    private static readonly Style PlainHeaderStyle =
        Box().Flex().Padding(0f).PadX(GenUI.GapTiny).MarginLeft(-GenUI.GapTiny).Grow().MinWidth(0f)
            .TextColor(UnityEngine.Color.white);

    // Cell style per width and column style, made on first use. Keyed on what the style is made of and not on the
    // column, so columns can be built again every frame (to capture what is on screen) without leaving a style
    // behind each time. That makes a column's own `Style` part of the key by reference: keep it a stable instance.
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

    private static Style Justify(TableCellAlign align)
    {
        return align switch
        {
            TableCellAlign.Center => Box().JustifyCenter(),
            TableCellAlign.End => Box().JustifyEnd(),
            _ => Box().JustifyStart()
        };
    }

    // Header buttons centre their label by default; this moves it to match the column's alignment.
    private static readonly StyleCache<(bool sortable, TableCellAlign? align)> TableHeaderButtonStyles = new(k =>
    {
        var style = k.sortable ? SortableHeaderStyle : PlainHeaderStyle;
        return k.align is { } align ? Justify(align).Merge(style) : style;
    });

    // A header cell has the same padding as a row cell. Fill columns are sized from a zero basis, so padding is part of
    // the width they get: with different padding the header's columns would drift away from the rows'. The header
    // button cancels the left padding with a negative margin (see SortableHeaderStyle) to keep its highlight padded.
    private static readonly StyleCache<ValueTuple<Style>> TableHeaderCellStyles = new(k => k.Item1);

    private static Style GetTableCellStyle<TRow>(TableColumn<TRow> column)
    {
        return TableCellStyles.Get((column.Width.Px, column.Width.Grow, column.Style, column.Align));
    }

    private static Style GetTableHeaderCellStyle<TRow>(TableColumn<TRow> column)
    {
        return TableHeaderCellStyles.Get(ValueTuple.Create(GetTableCellStyle(column)));
    }

    // Cells are keyed by column under their row, so a cell keeps its node (and any state) while its row scrolls.
    private static string TableCellId(int column)
    {
        for (var i = TableCellIds.Count; i <= column; i++) TableCellIds.Add("c" + i);
        return TableCellIds[column];
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     Table: a header above a <see cref="List{T}" /> of rows. Like in HTML, a row is a node of its own that the
        ///     cells are nested in, so it can be painted as a whole: it paints its zebra, hover and selection. Every row
        ///     is a flex row whose cells take their width from <see cref="TableColumn{TRow}.Width" />, so header and rows
        ///     line up.
        ///     Rows have a fixed <paramref name="rowHeight" /> and are virtualized by the list: only those in view (plus
        ///     <paramref name="overscan" />) exist, and they are destroyed when scrolled out, so cells should not carry
        ///     state that <paramref name="rowKey" /> does not identify.
        ///     Sorting is optional. With <paramref name="sortable" />, headers of columns that have a
        ///     <see cref="TableColumn{TRow}.Sort" /> can be clicked and the table keeps the sorting itself.
        ///     To own it instead, pass <paramref name="sorting" /> and <paramref name="onSortingChange" />: then
        ///     <paramref name="rows" /> are drawn in the order given, so sort them yourself with
        ///     <see cref="TableSorting.Apply{TRow}" />.
        ///     Filtering is the caller's input: rows whose <paramref name="searchText" /> does not contain
        ///     <paramref name="filter" /> (any case) are left out. The table draws no search box, so the caller can put
        ///     one wherever it likes and keep the text.
        ///     The table remembers its sorted and filtered rows while <paramref name="rows" /> and
        ///     <paramref name="filter" /> are the same: to change the rows, pass a new list.
        ///     Columns may be built again every frame, to capture what is on screen.
        ///     <paramref name="onRowClick" /> fires on mouse-down, after the cells are drawn and without consuming the
        ///     event. A control in a cell that took the click (a button, an input) keeps it from the row.
        ///     <paramref name="onRowHover" /> is called every frame the mouse is over a row, for tooltips.
    ///     <paramref name="drawRow" /> is called for every row drawn, over the row's stripe and under its cells, to
    ///     paint a selection, a mark or anything else behind it.
        ///     By default the table is as tall as its rows, up to <paramref name="maxRowsVisibleAtOnce" />.
        ///     Give <paramref name="style" /> a height, or a flex grow (<c>Flex1().MinHeight(0f)</c> to take the space a
        ///     parent has left), and the caller sizes the table instead: the header takes what it needs and the list
        ///     scrolls in the rest, whatever the number of rows, so it does not change size while rows are filtered.
        ///     <paramref name="maxRowsVisibleAtOnce" /> is then only a first guess of how many rows that is.
        /// </summary>
        public void Table<TRow>(
            IReadOnlyList<TRow> rows,
            IReadOnlyList<TableColumn<TRow>> columns,
            float rowHeight = UIUtility.ButtonHeight,
            int? maxRowsVisibleAtOnce = null,
            Func<TRow, string>? rowKey = null,
            Action<Rect, TRow>? drawRow = null,
            Action<TRow>? onRowClick = null,
            Action<Rect, TRow>? onRowHover = null,
            int overscan = 2,
            TableSorting? sorting = null,
            Action<TableSorting?>? onSortingChange = null,
            bool sortable = false,
            Func<TRow, string?>? searchText = null,
            string? filter = null,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            // A table the caller gives a size (a height, or a flex grow) keeps it: the header takes what it needs and
            // the list the rest.
            var sizedByCaller = style is { height: not null } or { flexGrow: > 0f };

            branch.Div(table =>
            {
                var state = table.UpsertState("table", () => new TableState<TRow>());

                // Controlled: the caller sorts and tells us how. Otherwise the table does, if it was asked to.
                var controlled = onSortingChange != null;
                if (!controlled)
                {
                    sorting = state.Sorting;
                    if (sortable) onSortingChange = s => state.Sorting = s;
                }

                var view = state.GetView(columns, rows, sorting, !controlled && sortable, searchText, filter);

                var count = view.Count;
                var visibleRows = Mathf.Clamp(count, 1, maxRowsVisibleAtOnce ?? Math.Max(count, 1));
                // A table that fills a space does not know how many rows fit, so it always has room for the scrollbar.
                var scrolls = sizedByCaller || count > visibleRows;

                table.Div(header =>
                    {
                        for (var c = 0; c < columns.Count; c++)
                        {
                            var column = columns[c];
                            var info = new TableHeader(column.Header, c, sorting,
                                column.Sort != null ? onSortingChange : null, column.Align);
                            header.Div(cell => column.DrawHeader(cell, info),
                                style: GetTableHeaderCellStyle(column), id: TableCellId(c));
                        }
                    }, r => Widgets.DrawLineHorizontal(r.x, r.yMax, r.width, PawnTable.BorderColor),
                    style: TableHeaderStyles.Get(scrolls));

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
                                style: GetTableCellStyle(column), id: TableCellId(c));
                        }
                    }, rowHeight, visibleRows, rowKey, overscan,
                    (item, index) => r => DrawTableRow(r, index, item, drawRow, onRowHover),
                    onRowClick == null ? null : (item, _) => r => DoTableRowClick(r, item, onRowClick),
                    sizedByCaller ? TableListFillStyle : scrolls ? null : TableListFitsStyle);
            }, style: style == null ? TableRootStyle : style.Merge(TableRootStyle), id: key);
        }
    }

    /// <summary>
    ///     Reports a click on a row, from after its cells are drawn: a button or input in a cell has taken the event by
    ///     then (it is no longer a mouse-down), and that click is not for the row.
    /// </summary>
    private static void DoTableRowClick<TRow>(Rect r, TRow item, Action<TRow> onRowClick)
    {
        if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Mouse.IsOver(r))
            onRowClick(item);
    }

    /// <summary>
    ///     Paints a row: zebra, then whatever the caller draws over it, then hover.
    /// </summary>
    private static void DrawTableRow<TRow>(Rect r, int index, TRow item,
        Action<Rect, TRow>? drawRow, Action<Rect, TRow>? onRowHover)
    {
        if (index % 2 == 1) Widgets.DrawLightHighlight(r);
        drawRow?.Invoke(r, item);

        Widgets.DrawHighlightIfMouseover(r);

        // Every row registers, hovered or not: the sound plays when the hovered region's position in this frame's list
        // changes, which only differs between rows if the rows before it are in the list too.
        MouseoverSounds.DoRegion(r);
        if (!Mouse.IsOver(r)) return;

        onRowHover?.Invoke(r, item);
    }

    /// <summary>
    ///     How wide a column is. Every column declares it, so the header and every row, which are laid out on their own,
    ///     line up without measuring each other, and nothing moves as rows scroll in.
    /// </summary>
    public readonly record struct TableColumnWidth(float Px, float Grow)
    {
        /// <summary>
        ///     A fixed width in pixels.
        /// </summary>
        public static TableColumnWidth Fixed(float px)
        {
            return new TableColumnWidth(px, 0f);
        }

        /// <summary>
        ///     A share of the space left over by the fixed columns, in proportion to <paramref name="grow" />.
        /// </summary>
        public static TableColumnWidth Fill(float grow = 1f)
        {
            return new TableColumnWidth(0f, grow);
        }
    }

    /// <summary>
    ///     Where a column's content sits in its cell, and its header label above it.
    /// </summary>
    public enum TableCellAlign
    {
        Start,
        Center,
        End
    }

    /// <summary>
    ///     A table column. Build columns once and keep them (a static field, say): the styles are made on first use
    ///     and reused every frame.
    /// </summary>
    public sealed record TableColumn<TRow>(string Header, Action<UIBranch, TRow> Cell)
    {
        // These two are deliberately not a generic By<TKey>. EditCompileReload (Debug builds) emits a broken
        // ECR.Ptrs field reference for a generic method inside a generic type, and Mono hard-crashes when it
        // first compiles it. Boxing a key costs nothing here: rows are only sorted when the view is rebuilt.

        private static readonly Style TextCellStyle = Box().NoWrap().MinWidth(0f);
        public TableColumnWidth Width { get; init; } = TableColumnWidth.Fill();

        /// <summary>
        ///     Merged over the cell's base. Used for the header cell too, so alignment carries over.
        /// </summary>
        public Style? Style { get; init; }

        /// <summary>
        ///     Aligns the cell's content and the header label along the row. Unset leaves cells at the start and
        ///     headers as the header button draws them (centred).
        /// </summary>
        public TableCellAlign? Align { get; init; }

        /// <summary>
        ///     Called every frame the mouse is over this column's cell in a row, for tooltips. Runs in addition to the
        ///     table's <c>onRowHover</c>.
        /// </summary>
        public Action<Rect, TRow>? OnCellHover { get; init; }

        /// <summary>
        ///     How to order rows by this column. With it, and a table given <c>onSortingChange</c>, the header
        ///     sorts. The table only shows and reports the sorting: order the rows with
        ///     <see cref="TableSorting.Apply{TRow}" />.
        /// </summary>
        public Comparison<TRow>? Sort { get; init; }

        /// <summary>
        ///     Draws the header's content in place of the plain label, or of the default sorting header.
        /// </summary>
        public Action<UIBranch, TableHeader> DrawHeader { get; init; } = TableHeader.DrawDefaultTableHeader;

        /// <summary>
        ///     A column of plain text on one line, sorted by that text.
        /// </summary>
        public static TableColumn<TRow> Text(string header, Func<TRow, string> getText,
            TableColumnWidth? width = null, Color? color = null, TableCellAlign? align = null,
            StringComparison comparison = StringComparison.OrdinalIgnoreCase)
        {
            var style = color == null ? TextCellStyle : Box().TextColor(color).Merge(TextCellStyle);
            return new TableColumn<TRow>(header, (cell, row) => cell.Text(getText(row), style))
            {
                Align = align ?? TableCellAlign.Start,
                Width = width ?? TableColumnWidth.Fill(),
                Sort = ByText(getText, comparison)
            };
        }

        /// <summary>
        ///     Builds a <see cref="Sort" /> from a key. Any <see cref="IComparable" /> works, nulls first.
        ///     Use <see cref="ByText" /> for strings, which sorts by an explicit string comparison.
        /// </summary>
        public static Comparison<TRow> By(Func<TRow, IComparable?> key)
        {
            return (a, b) =>
            {
                var x = key(a);
                var y = key(b);
                if (x == null) return y == null ? 0 : -1;
                return y == null ? 1 : x.CompareTo(y);
            };
        }

        /// <summary>
        ///     Builds a <see cref="Sort" /> from a text key, case-insensitive unless told otherwise.
        /// </summary>
        public static Comparison<TRow> ByText(Func<TRow, string?> key,
            StringComparison comparison = StringComparison.OrdinalIgnoreCase)
        {
            return (a, b) => string.Compare(key(a), key(b), comparison);
        }
    }

    /// <summary>
    ///     The column rows are sorted by (its index) and the direction. The caller owns it, like
    ///     <c>v-model:sorting</c>: the table shows it in the headers and reports changes, but never sorts.
    /// </summary>
    public readonly record struct TableSorting(int Column, bool Descending)
    {
        /// <summary>
        ///     <paramref name="rows" /> as a new list in this order, stable. Call it where the view is rebuilt
        ///     (after filtering, say), not every frame.
        /// </summary>
        public List<TRow> Apply<TRow>(IEnumerable<TRow> rows, IReadOnlyList<TableColumn<TRow>> columns)
        {
            if (columns[Column].Sort is not { } sort) return [.. rows];

            var comparer = Comparer<TRow>.Create(sort);
            return Descending ? [.. rows.OrderByDescending(r => r, comparer)] : [.. rows.OrderBy(r => r, comparer)];
        }
    }

    /// <summary>
    ///     What a column's <see cref="TableColumn{TRow}.DrawHeader" /> sees: its label, whether and how it is
    ///     sorted, and a way to sort. Made fresh every frame, so the column itself stays a static definition.
    /// </summary>
    public readonly struct TableHeader(
        string label,
        int column,
        TableSorting? sorting,
        Action<TableSorting?>? onSortingChange,
        TableCellAlign? align = null)
    {
        public TableCellAlign? Align => align;

        public string Label => label;

        /// <summary>
        ///     Whether clicking sorts: the column has a sort and the table was given <c>onSortingChange</c>.
        /// </summary>
        public bool Sortable => onSortingChange != null;

        public TableSortDirection Sorted =>
            sorting is { } s && s.Column == column
                ? s.Descending ? TableSortDirection.Descending : TableSortDirection.Ascending
                : TableSortDirection.None;

        /// <summary>
        ///     Cycles ascending, descending, off (descending, ascending, off when <paramref name="descendingFirst" />).
        ///     A click on another column starts a new cycle.
        /// </summary>
        public void ToggleSorting(bool descendingFirst = false)
        {
            if (onSortingChange == null) return;

            if (sorting is not { } s || s.Column != column)
                onSortingChange(new TableSorting(column, descendingFirst));
            else
                onSortingChange(s.Descending == descendingFirst ? new TableSorting(column, !descendingFirst) : null);
        }

        public static void DrawDefaultTableHeader(UIBranch cell, TableHeader header)
        {
            string icon = null!;
            if (header.Sorted != TableSortDirection.None)
                icon = header.Sorted == TableSortDirection.Descending ? " ▼" : " ▲";
            cell.Button(header.Label + icon, onClick: _ => header.ToggleSorting(), variant: ComponentVariant.Ghost,
                disabled: !header.Sortable, style: TableHeaderButtonStyles.Get((header.Sortable, header.Align)));
        }
    }

    /// <summary>
    ///     What a table keeps between frames when the caller does not: its own sorting, and the rows as sorted and
    ///     filtered. The view is only rebuilt when something it depends on changes.
    /// </summary>
    private sealed class TableState<TRow>
    {
        public TableSorting? Sorting;
        private int _count;
        private string? _filter;
        private bool _sortedHere;
        private TableSorting? _sorting;
        private IReadOnlyList<TRow>? _source;
        private IReadOnlyList<TRow>? _view;

        public IReadOnlyList<TRow> GetView(IReadOnlyList<TableColumn<TRow>> columns, IReadOnlyList<TRow> rows,
            TableSorting? sorting, bool sortHere, Func<TRow, string?>? searchText, string? filter)
        {
            // `rows` is compared by reference: to change the rows, pass a new list.
            if (_view != null && ReferenceEquals(_source, rows) && _count == rows.Count && _sorting == sorting
                && _sortedHere == sortHere && _filter == filter)
                return _view;

            IEnumerable<TRow> passing = rows;
            var filtered = searchText != null && !filter.NullOrEmpty();
            if (filtered)
                passing = passing.Where(row =>
                    searchText!(row)?.IndexOf(filter!, StringComparison.OrdinalIgnoreCase) >= 0);

            _view = sortHere && sorting is { } s ? s.Apply(passing, columns) : filtered ? [.. passing] : rows;
            _source = rows;
            _count = rows.Count;
            _sorting = sorting;
            _sortedHere = sortHere;
            _filter = filter;
            return _view;
        }
    }
}