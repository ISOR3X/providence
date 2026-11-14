namespace Providence;

/// <summary>
///     Switches rows on and off by a property they have, such as the mod a def comes from or the work it disables. The
///     options are whatever values the rows have; a row with none shows up under "None".
/// </summary>
/// <param name="title">Heading of the filter.</param>
/// <param name="values">The values of one row; empty or null when it has none.</param>
public sealed class RowFilter_Property<T>(string title, Func<T, IEnumerable<string>?> values)
    : RowFilter_ToggleableList<T, string>(title, s => s, []) where T : class
{
    /// <summary>A property with at most one value per row.</summary>
    public RowFilter_Property(string title, Func<T, string?> value)
        : this(title, row => value(row) is { Length: > 0 } v ? [v] : null)
    {
    }

    protected override void Initialize(IReadOnlyList<T> allRows)
    {
        allOptions =
        [
            .. allRows.SelectMany(row => values(row) ?? []).Where(v => !string.IsNullOrEmpty(v)).Distinct()
                .OrderBy(v => v)
        ];
    }

    protected override IReadOnlyList<string>? GetOptions(T row)
    {
        var options = values(row)?.Where(v => !string.IsNullOrEmpty(v)).ToList();
        return options is { Count: > 0 } ? options : null;
    }
}
