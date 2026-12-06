using Void;

namespace Providence;

/// <summary>
///     A filter in the side panel of a <see cref="Window_Table{T}" />. It decides which rows pass, draws its own
///     controls, and calls <see cref="MarkDirty" /> when what it lets through changed.
/// </summary>
public abstract class RowFilter<TRow>
{
    private Action? _onChanged;
    private FilterChip? _chip;
    private bool _chipStale = true;

    internal void Setup(IReadOnlyList<TRow> allRows, Action onChanged)
    {
        _onChanged = onChanged;
        Initialize(allRows);
        Initialized(allRows);
    }

    /// <summary>
    ///     Called after <see cref="Initialize" />, for what a base class works out from the rows without the subclass
    ///     having to call it.
    /// </summary>
    private protected virtual void Initialized(IReadOnlyList<TRow> allRows)
    {
    }

    protected virtual void Initialize(IReadOnlyList<TRow> allRows)
    {
    }

    public abstract bool Passes(TRow row);

    public abstract void DrawFilter(UIBranch builder);

    /// <summary>
    ///     What the chip above the rows says, or null while the filter is in its default state. Rebuilt only after
    ///     <see cref="MarkDirty" />, so it is cheap to ask for every frame.
    /// </summary>
    public FilterChip? Chip
    {
        get
        {
            if (!_chipStale) return _chip;
            _chip = BuildChip();
            _chipStale = false;
            return _chip;
        }
    }

    /// <summary>Puts the filter back in its default state: what the chip's × does.</summary>
    public abstract void Reset();

    /// <summary>
    ///     Describes the filter's state in one chip, or null while it is in its default state and has nothing to show.
    /// </summary>
    protected abstract FilterChip? BuildChip();

    protected void MarkDirty()
    {
        _chipStale = true;
        _onChanged?.Invoke();
    }
}

/// <summary>One filter's entry in the strip above the rows.</summary>
/// <param name="Text">Short enough for one line, such as "Mod: Core, Royalty +3".</param>
/// <param name="Tooltip">The full version, for when <paramref name="Text" /> was shortened.</param>
public readonly record struct FilterChip(string Text, string? Tooltip = null);