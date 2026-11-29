namespace Providence;

/// <summary>
///     How well each thing in a picker fits what is being edited, worked out once per item and remembered: the target
///     does not change while a picker for it is open.
///     <para>
///         Two separate questions. <i>Compatible</i>: it would be added and would work. <i>Within limits</i>: it breaks
///         none of the rules the game keeps to when it makes such a thing itself. Neither says it may not be picked;
///         both only say what picking it costs.
///     </para>
/// </summary>
public abstract class PickerFit<T> where T : notnull
{
    private readonly Dictionary<T, Result> _cache = [];

    /// <summary>Nothing is in the way of adding the item, so adding it adds what it says.</summary>
    public bool Compatible(T item)
    {
        return Of(item).Problems.Count == 0;
    }

    /// <summary>The item breaks none of the game's rules.</summary>
    public bool WithinLimits(T item)
    {
        return Of(item).Limits.Count == 0;
    }

    /// <summary>What is wrong with adding the item, one line each; empty when it is compatible.</summary>
    public IReadOnlyList<string> Problems(T item)
    {
        return Of(item).Problems;
    }

    /// <summary>The rules the item breaks, one line each; empty when it is within limits.</summary>
    public IReadOnlyList<string> Limits(T item)
    {
        return Of(item).Limits;
    }

    /// <summary>Short text for a table cell: the main problem, or nothing.</summary>
    public string Status(T item)
    {
        return Of(item).Status;
    }

    /// <summary>Forgets every answer, for when what they are judged against has changed.</summary>
    public void Invalidate()
    {
        _cache.Clear();
    }

    /// <summary>Adds what is wrong with the item, and which rules it breaks, to <paramref name="result" />.</summary>
    protected abstract void Check(T item, Result result);

    private Result Of(T item)
    {
        if (_cache.TryGetValue(item, out var result)) return result;
        result = new Result();
        Check(item, result);
        return _cache[item] = result;
    }

    protected sealed class Result
    {
        private readonly List<string> _limits = [];
        private readonly List<string> _problems = [];

        public IReadOnlyList<string> Problems => _problems;
        public IReadOnlyList<string> Limits => _limits;
        public string Status { get; private set; } = "";

        /// <param name="text">The reason in full.</param>
        /// <param name="shortText">The reason in a word, shown as the status if it is the first problem.</param>
        public void Problem(string text, string shortText)
        {
            _problems.Add(text);
            if (Status.Length == 0) Status = shortText;
        }

        public void Limit(string text)
        {
            _limits.Add(text);
        }
    }
}
