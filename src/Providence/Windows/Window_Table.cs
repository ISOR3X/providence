using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A <see cref="Window_Picker{T}" /> that shows its rows in a sortable table; click a row to select it. With a
///     draft, the click also toggles the row.
/// </summary>
/// <param name="rows">Everything that can be picked, before filtering.</param>
/// <param name="columns">
///     The columns. A column with a <see cref="ComponentTable.TableColumn{TRow}.Sort" /> can be sorted by clicking its header.
/// </param>
/// <inheritdoc cref="Window_Picker{T}" path="/param" />
public class Window_Table<T>(
    IReadOnlyList<T> rows,
    IReadOnlyList<ComponentTable.TableColumn<T>> columns,
    Window owner,
    string title = "Table",
    IReadOnlyList<RowFilter<T>>? filters = null,
    Func<T, string>? searchText = null,
    Func<T?>? current = null,
    Action<UIBranch, T?, T?>? detailsSlot = null,
    Action<Rect, T>? onRowHover = null,
    Action<T>? onPreview = null,
    Action<T>? onApply = null,
    Action? onRevert = null,
    bool closeOnApply = true,
    Func<T, string>? rowLabel = null,
    Func<string>? noCurrentLabel = null,
    Func<T, bool>? isOwned = null,
    Func<T, string?>? rowTooltip = null,
    IPickerDraft<T>? draft = null,
    Action<UIBranch>? summarySlot = null)
    : Window_Picker<T>(rows, owner, title, filters, searchText, current, detailsSlot, onRowHover, onPreview, onApply,
        onRevert, closeOnApply, rowLabel, noCurrentLabel, rowTooltip, draft,
        summarySlot)
{
    private readonly ComponentTable.TableHandle<T> _table = new();
    private IReadOnlyList<ComponentTable.TableColumn<T>>? _columns;

    protected override void DrawContent(UIBranch area, IReadOnlyList<T> view)
    {
        // Filtering and search already happened in the view, so the table only sorts.
        _columns ??= Draft == null ? columns : [ToggleColumn(Draft), .. columns];
        area.Table(view, _columns, new ComponentTable.TableOptions<T>
        {
            DrawRow = (r, row, _) => DrawRow(r, row),
            OnRowClick = Draft == null ? Select : row => Toggle(Draft, row),
            OnRowHover = OnRowHover,
            RowTooltip = RowTooltip,
            Handle = _table
        }, Box().Flex1().MinHeight(0f));
    }

    protected override void Reveal(T row, bool toTop)
    {
        if (toTop) _table.ScrollToTop(row);
        else _table.ScrollIntoView(row);
    }

    // Toggling a row also selects it, so the details show what was just changed.
    private void Toggle(IPickerDraft<T> toggles, T row)
    {
        toggles.Toggle(row);
        Select(row);
    }

    // Shows what is in the draft; a click on it does what a click on the rest of the row does.
    private ComponentTable.TableColumn<T> ToggleColumn(IPickerDraft<T> toggles)
    {
        return new ComponentTable.TableColumn<T>("", (cell, row) =>
            cell.Checkbox(toggles.Has(row), _ => Toggle(toggles, row)))
        {
            Width = ComponentTable.TableColumnWidth.Fixed(36f)
        };
    }

    private void DrawRow(Rect r, T row)
    {
        if (isOwned?.Invoke(row) == true)
            Widgets.DrawBoxSolid(r, new Color(1f, 0.94f, 0.5f, 0.08f));

        if (IsHighlighted(row)) Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
    }
}