using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A <see cref="Window_Picker{T}" /> that shows its rows as a wrapping, scrolling grid of square cells. The grid
///     draws each cell's highlight, hover and click; <c>drawItem</c> only draws what is inside.
///     <para>Apply closes the window.</para>
/// </summary>
/// <param name="rows">Everything that can be picked, before filtering.</param>
/// <param name="drawItem">Draws one row into its cell.</param>
/// <param name="owner">The window this one belongs to; it closes along with it.</param>
/// <param name="filters">Shown in a panel to the left of the grid.</param>
/// <param name="searchText">
///     The text of a row that the search box looks in. Without it there is no search box.
/// </param>
/// <param name="onAdd">Called with the selected row when Apply is clicked, which needs a selection.</param>
/// <param name="selectedItemSlot">Shown in the bottom bar, next to Apply. Gets the selected row, if there is one.</param>
/// <param name="onRowHover">Called every frame the mouse is over a cell, for tooltips.</param>
/// <param name="isCurrent">Cells for which this is true are highlighted, e.g. what the pawn has now.</param>
/// <param name="onSelect">Called with a row when its cell is clicked.</param>
/// <param name="onCancel">Called when the window closes without Apply.</param>
/// <param name="cellSize">Width and height of a cell to start with; a slider under the grid changes it.</param>
public class Window_Grid<T>(IReadOnlyList<T> rows, Action<Rect, T> drawItem, Window owner,
    IReadOnlyList<RowFilter<T>>? filters = null, Func<T, string>? searchText = null, Action<T>? onAdd = null,
    Action<UIBranch, T?>? selectedItemSlot = null, Action<Rect, T>? onRowHover = null,
    Func<T, bool>? isCurrent = null, Action<T>? onSelect = null, Action? onCancel = null, float cellSize = 64f)
    : Window_Picker<T>(rows, owner, filters, searchText, onAdd, selectedItemSlot, onRowHover, onSelect, onCancel)
{
    private const int MinCellSize = 32;
    private const int MaxCellSize = 128;
    private const int CellSizeStep = 4;

    // The slider changes it, so it is a field; the constructor's cellSize is only where it starts.
    private int _cellSize = Mathf.Clamp(Mathf.RoundToInt(cellSize), MinCellSize, MaxCellSize);

    protected override string Title => "Grid";

    protected override bool CloseOnApply => true;

    protected override void DrawToolbar(UIBranch row)
    {
        row.Slider(_cellSize, v => _cellSize = v, MinCellSize, MaxCellSize, CellSizeStep);
    }

    protected override void DrawContent(UIBranch area, IReadOnlyList<T> view)
    {
        area.Div(items =>
        {
            foreach (var item in view)
                items.Div(draw: r => DrawCell(r, item), style: Box().Width(_cellSize).Height(_cellSize));
        }, style: Row().OverflowYScroll().FlexWrap().Flex1().MinHeight(0f).Gap(GenUI.GapTiny).JustifyStart().ItemsStart());
    }

    private void DrawCell(Rect r, T item)
    {
        if (IsSelected(item) || isCurrent?.Invoke(item) == true) Widgets.DrawHighlight(r);
        else Widgets.DrawLightHighlight(r);
        Widgets.DrawHighlightIfMouseover(r);

        drawItem(r, item);

        if (Mouse.IsOver(r)) OnRowHover(r, item);
        if (Widgets.ButtonInvisible(r)) Select(item);
    }
}
