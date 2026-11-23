namespace Void.Components;

public static partial class ComponentTable
{
    public enum TableSortDirection
    {
        None,
        Ascending,
        Descending
    }

    /// <summary>
    ///     The column rows are sorted by (its <see cref="TableColumn{TRow}.Id" />) and the direction. A column is named,
    ///     not numbered, so the sorting survives columns being added, removed or reordered.
    /// </summary>
    public readonly record struct TableSorting(string Column, bool Descending)
    {
        /// <summary>
        ///     The column this sorts by, if it is among <paramref name="columns" /> and can sort.
        /// </summary>
        public TableColumn<TRow>? Find<TRow>(IReadOnlyList<TableColumn<TRow>> columns)
        {
            foreach (var column in columns)
                if (column.Id == Column)
                    return column.IsSortable ? column : null;
            return null;
        }

        /// <summary>
        ///     <paramref name="rows" /> as a new list in this order, stable. Call it where the view is rebuilt, not every
        ///     frame. A column without a sort, or one that is not there, leaves the order as it is.
        /// </summary>
        public List<TRow> Apply<TRow>(IEnumerable<TRow> rows, IReadOnlyList<TableColumn<TRow>> columns)
        {
            var column = Find(columns);
            if (column == null) return [.. rows];

            if (column.SortKey is { } keyOf)
            {
                // Each row is asked for its key once, then the rows are ordered by them.
                var items = rows as IReadOnlyList<TRow> ?? [.. rows];
                var keys = new object?[items.Count];
                var order = new int[items.Count];
                for (var i = 0; i < keys.Length; i++)
                {
                    keys[i] = keyOf(items[i]);
                    order[i] = i;
                }

                var keyComparer = column.SortKeyComparer ?? Comparer<object?>.Default;
                var ordered = Descending
                    ? order.OrderByDescending(i => keys[i], keyComparer)
                    : order.OrderBy(i => keys[i], keyComparer);

                var result = new List<TRow>(items.Count);
                foreach (var i in ordered) result.Add(items[i]);
                return result;
            }

            var comparer = Comparer<TRow>.Create(column.Sort!);
            return Descending ? [.. rows.OrderByDescending(r => r, comparer)] : [.. rows.OrderBy(r => r, comparer)];
        }
    }

    /// <summary>
    ///     The sorting of a table and its sorted rows. Pass one in <see cref="TableOptions{TRow}.Sort" /> and the headers
    ///     of columns with a <see cref="TableColumn{TRow}.Sort" /> sort by click; read or set <see cref="Sorting" /> to
    ///     follow or drive it from outside. The sorted rows are kept while the rows given are the same list (by reference
    ///     and count) and the sorting is the same: to change the rows, pass a new list, or call
    ///     <see cref="Invalidate" /> after changing the list in place.
    /// </summary>
    public sealed class TableSortState<TRow>
    {
        private TableSorting? _builtWith;
        private int _count;
        private Action<TableSorting?>? _setter;
        private IReadOnlyList<TRow>? _source;
        private IReadOnlyList<TRow>? _view;

        public TableSorting? Sorting { get; set; }

        /// <summary>
        ///     What a header click sets. One delegate for the life of the state, not one per frame.
        /// </summary>
        internal Action<TableSorting?> Setter => _setter ??= s => Sorting = s;

        /// <summary>
        ///     Forgets the sorted rows, so the next frame sorts again.
        /// </summary>
        public void Invalidate()
        {
            _view = null;
        }

        /// <summary>
        ///     <paramref name="rows" /> in the current order. Unsorted, that is <paramref name="rows" /> itself.
        /// </summary>
        public IReadOnlyList<TRow> GetView(IReadOnlyList<TRow> rows, IReadOnlyList<TableColumn<TRow>> columns)
        {
            if (Sorting is not { } sorting || sorting.Find(columns) == null) return rows;

            if (_view != null && ReferenceEquals(_source, rows) && _count == rows.Count && _builtWith == sorting)
                return _view;

            _view = sorting.Apply(rows, columns);
            _source = rows;
            _count = rows.Count;
            _builtWith = sorting;
            return _view;
        }
    }
}
