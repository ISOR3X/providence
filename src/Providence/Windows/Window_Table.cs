using RimWorld;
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
///     The columns. A column with a <see cref="TableColumn{TRow}.Sort" /> can be sorted by clicking its header.
/// </param>
/// <param name="owner">The window this one belongs to; it closes along with it.</param>
/// <param name="filters">Shown in a panel to the left of the table.</param>
/// <param name="searchText">
///     The text of a row that the search box looks in. Without it there is no search box.
/// </param>
/// <param name="onAdd">Called with the selected row when Apply is clicked, which needs a selection.</param>
/// <param name="selectedItemSlot">Shown in the bottom bar, next to Apply. Gets the selected row, if there is one.</param>
/// <param name="onRowHover">Called every frame the mouse is over a row, for tooltips.</param>
public class Window_Table<T>(IReadOnlyList<T> rows, IReadOnlyList<TableColumn<T>> columns, Window owner,
    IReadOnlyList<RowFilter<T>>? filters = null, Func<T, string>? searchText = null, Action<T>? onAdd = null,
    Action<UIBranch, T?>? selectedItemSlot = null, Action<Rect, T>? onRowHover = null)
    : Window_Picker<T>(rows, owner, filters, searchText, onAdd, selectedItemSlot, onRowHover)
{
    protected override string Title => "Table";

    protected override void DrawContent(UIBranch area, IReadOnlyList<T> view)
    {
        // Filtering and search already happened in the view, so the table only sorts.
        area.Table(view, columns, highlightRow: IsSelected, onRowClick: Select, onRowHover: OnRowHover,
            sortable: true, style: Box().Flex1().MinHeight(0f));
    }
}
