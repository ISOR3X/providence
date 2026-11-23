using Verse;

namespace Void;

/// <summary>
///     Rows whose text contains a query (any case), kept while the source list and the query are the same, so a search
///     box can filter a long list without doing it again every frame. Hold one per list, as a field.
/// </summary>
public sealed class TextFilter<T>(Func<T, string?> text)
{
    private int _count;
    private string? _query;
    private IReadOnlyList<T>? _source;
    private IReadOnlyList<T>? _view;

    /// <summary>
    ///     <paramref name="source" /> itself for an empty query, else the rows that match, as a list that stays the same
    ///     object until the source (a different list, or a different count) or the query changes.
    /// </summary>
    public IReadOnlyList<T> Get(IReadOnlyList<T> source, string? query)
    {
        if (query.NullOrEmpty()) return source;

        if (_view != null && ReferenceEquals(_source, source) && _count == source.Count && _query == query)
            return _view;

        _view = [.. source.Where(row => text(row)?.IndexOf(query!, StringComparison.OrdinalIgnoreCase) >= 0)];
        _source = source;
        _count = source.Count;
        _query = query;
        return _view;
    }

    /// <summary>
    ///     Forgets the filtered rows, for a source list changed in place.
    /// </summary>
    public void Invalidate()
    {
        _view = null;
    }
}
