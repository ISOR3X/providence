using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A <see cref="Window_Picker{T}" /> that shows its rows in a sortable table; click a row to select it.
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
    Func<T, string?>? rowTooltip = null)
    : Window_Picker<T>(rows, owner, title, filters, searchText, current, detailsSlot, onRowHover, onPreview, onApply,
        onRevert, closeOnApply, rowLabel, noCurrentLabel, rowTooltip)
{
    protected override void DrawContent(UIBranch area, IReadOnlyList<T> view)
    {
        // Filtering and search already happened in the view, so the table only sorts.
        area.Table(view, columns, drawRow: DrawRow, onRowClick: Select, onRowHover: OnRowHover,
            rowTooltip: RowTooltip,
            style: Box().Flex1().MinHeight(0f));
    }

    private void DrawRow(Rect r, T row)
    {
        
        if (isOwned?.Invoke(row) == true)
            Widgets.DrawBoxSolid(r, new Color(1f, 0.94f, 0.5f, 0.08f));

        if (IsHighlighted(row))
        {
            // Widgets.DrawHighlight(r);
            Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
        }
            // Widgets.DrawHighlightSelected(r);
    }
}