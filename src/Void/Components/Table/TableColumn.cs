using RimWorld;
using UnityEngine;
using Verse;
using static Void.Styles;

namespace Void.Components;

public static partial class ComponentTable
{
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

    // One comparer per string comparison, indexed by its value, for the sort keys of text columns.
    private static readonly IComparer<object?>[] TextKeyComparers = Enum.GetValues<StringComparison>()
        .Select(c => Comparer<object?>.Create((a, b) => string.Compare((string?)a, (string?)b, c)))
        .ToArray();

    private static string FormatValue(IComparable? value, string? format)
    {
        return value is IFormattable formattable && format != null
            ? formattable.ToString(format, null)
            : value?.ToString() ?? "";
    }

    /// <summary>
    ///     A table column. Columns may be built every frame (the styles are cached by what they hold), or once and kept
    ///     (a static field, say) when they do not capture anything that changes.
    /// </summary>
    public sealed record TableColumn<TRow>(string Header, Action<UIBranch, TRow> Cell)
    {
        // The helpers below are deliberately not generic in a key type. EditCompileReload (Debug builds) emits a broken
        // ECR.Ptrs field reference for a generic method inside a generic type, and Mono hard-crashes when it
        // first compiles it. Boxing a key costs nothing here: rows are only sorted when the view is rebuilt, and
        // each row is asked for its key once.

        private static readonly Style TextCellStyle = Box().NoWrap().MinWidth(0f);

        private string? _id;

        /// <summary>
        ///     What the table's sorting names this column by. Unset, the header, which is enough unless two columns that
        ///     sort share one.
        /// </summary>
        public string Id
        {
            get => _id ?? Header;
            init => _id = value;
        }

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
        ///     How to order rows by this column, for an order that is not that of a single key. With this or a
        ///     <see cref="SortKey" />, and a table that has a <see cref="TableSortState{TRow}" /> (or is
        ///     <c>sortable</c>), clicking the header sorts by it. Compares two rows, so what it computes it computes for
        ///     every comparison: prefer <see cref="SortKey" />.
        /// </summary>
        public Comparison<TRow>? Sort { get; init; }

        /// <summary>
        ///     The value rows are ordered by in this column, nulls first. Any <see cref="IComparable" /> works (the
        ///     values of one column must be of one type). It is asked once per row when the rows are sorted.
        ///     Used in place of <see cref="Sort" /> when both are set.
        /// </summary>
        public Func<TRow, object?>? SortKey { get; init; }

        /// <summary>
        ///     How the <see cref="SortKey" /> values compare. Unset, by their own <see cref="IComparable" />.
        /// </summary>
        public IComparer<object?>? SortKeyComparer { get; init; }

        /// <summary>
        ///     Whether the header can sort by this column.
        /// </summary>
        public bool IsSortable => SortKey != null || Sort != null;

        /// <summary>
        ///     Draws the header's content in place of the plain label, or of the default sorting header.
        /// </summary>
        public Action<UIBranch, TableHeader> DrawHeader { get; init; } = TableHeader.DrawDefaultTableHeader;

        /// <summary>
        ///     A column of plain text on one line. With <paramref name="sortable" /> its header sorts the rows by that
        ///     text, by <paramref name="comparison" />; without, the header is just a label. Rows sort by
        ///     <paramref name="sortText" /> when given: for text that is coloured or marked up, which would otherwise sort by its markup.
        /// </summary>
        public static TableColumn<TRow> Text(string header, Func<TRow, string> getText,
            TableColumnWidth? width = null, Color? color = null, TableCellAlign? align = null,
            StringComparison comparison = StringComparison.OrdinalIgnoreCase, bool sortable = false,
            Func<TRow, string>? sortText = null)
        {
            var style = color == null ? TextCellStyle : Box().TextColor(color).Merge(TextCellStyle);
            return new TableColumn<TRow>(header, (cell, row) => cell.Text(getText(row), style))
            {
                Align = align ?? TableCellAlign.Start,
                Width = width ?? TableColumnWidth.Fill(),
                SortKey = sortable ? row => (sortText ?? getText)(row) : null,
                SortKeyComparer = sortable ? TextKeyComparers[(int)comparison] : null
            };
        }

        /// <summary>
        ///     A column that shows a value as text on one line. With <paramref name="sortable" /> its header sorts the
        ///     rows by that value, for any <see cref="IComparable" />: numbers sort as numbers, not as text.
        ///     <paramref name="format" /> formats a value that supports it (<c>"0.0"</c>, say). For text,
        ///     <see cref="Text" /> sorts by an explicit string comparison.
        /// </summary>
        public static TableColumn<TRow> Of(string header, Func<TRow, IComparable?> value, string? format = null,
            TableColumnWidth? width = null, Color? color = null, TableCellAlign? align = null, bool sortable = false)
        {
            var style = color == null ? TextCellStyle : Box().TextColor(color).Merge(TextCellStyle);
            return new TableColumn<TRow>(header, (cell, row) => cell.Text(FormatValue(value(row), format), style))
            {
                Align = align ?? TableCellAlign.Start,
                Width = width ?? TableColumnWidth.Fill(),
                SortKey = sortable ? row => value(row) : null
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
    ///     What a column's <see cref="TableColumn{TRow}.DrawHeader" /> sees: its label, whether and how it is
    ///     sorted, and a way to sort. Made fresh every frame, so the column itself stays a static definition.
    /// </summary>
    public readonly struct TableHeader(
        string label,
        string column,
        TableSorting? sorting,
        Action<TableSorting?>? onSortingChange,
        TableCellAlign? align = null)
    {
        public TableCellAlign? Align => align;

        /// <summary>
        ///     The style of a header's button, for a <see cref="TableColumn{TRow}.DrawHeader" /> that draws its own: it
        ///     fills the cell, highlight included, as the default header does.
        /// </summary>
        public Style ButtonStyle => TableHeaderButtonStyles.Get((Sortable, align));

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
            var icon = "";
            if (header.Sorted != TableSortDirection.None)
                icon = header.Sorted == TableSortDirection.Descending ? " ▼" : " ▲";
            cell.Button(header.Label + icon, onClick: _ => header.ToggleSorting(), variant: ComponentVariant.Ghost,
                disabled: !header.Sortable, style: TableHeaderButtonStyles.Get((header.Sortable, header.Align)));
        }
    }
}