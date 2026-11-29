namespace Providence;

/// <summary>Something wrong with what a draft would leave.</summary>
/// <param name="Text">The issue in one line.</param>
/// <param name="Limit">Whether it only breaks a rule of the game, rather than keeping something from working.</param>
/// <param name="Row">The row it is about; null when it is about the draft as a whole.</param>
public sealed record PickerIssue<T>(string Text, bool Limit, T? Row);

/// <summary>
///     The changes a picker collects before they are made, for a picker that adds and removes any number of rows at
///     once. Nothing changes until <see cref="Apply" />; closing the picker drops the draft.
/// </summary>
public interface IPickerDraft<T>
{
    /// <summary>Whether Apply would change anything.</summary>
    bool HasChanges { get; }

    /// <summary>What is wrong with what <see cref="Apply" /> would leave; none of it stops Apply.</summary>
    IReadOnlyList<PickerIssue<T>> Issues { get; }

    /// <summary>Raised after every change to the draft.</summary>
    event Action? Changed;

    /// <summary>Whether the row will be there after <see cref="Apply" />.</summary>
    bool Has(T row);

    /// <summary>Stages adding or removing the row, or takes that back.</summary>
    void Toggle(T row);

    /// <summary>Makes the changes.</summary>
    void Apply();
}
