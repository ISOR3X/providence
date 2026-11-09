using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A <see cref="Window_Picker{T}" /> that shows its rows as a wrapping, scrolling grid of square cells. The grid
///     draws each cell's highlight, hover and click; <c>drawItem</c> only draws what is inside.
/// </summary>
/// <param name="rows">Everything that can be picked, before filtering.</param>
/// <param name="drawItem">Draws one row into its cell.</param>
/// <param name="cellSize">Width and height of a cell to start with; a slider under the grid changes it.</param>
/// <inheritdoc cref="Window_Picker{T}" path="/param" />
public class Window_Grid<T>(IReadOnlyList<T> rows, Action<Rect, T> drawItem, Window owner,
    string title = "Grid", IReadOnlyList<RowFilter<T>>? filters = null, Func<T, string>? searchText = null,
    Func<T?>? current = null, Action<UIBranch, T?, T?>? detailsSlot = null, Action<Rect, T>? onRowHover = null,
    Action<T>? onPreview = null, Action<T>? onApply = null, Action? onRevert = null, bool closeOnApply = true,
    float cellSize = 64f)
    : Window_Picker<T>(rows, owner, title, filters, searchText, current, detailsSlot, onRowHover, onPreview, onApply,
        onRevert, closeOnApply)
{
    private const int MinCellSize = 32;
    private const int MaxCellSize = 128;
    private const int CellSizeStep = 4;

    // The slider changes it, so it is a field; the constructor's cellSize is only where it starts.
    private int _cellSize = Mathf.Clamp(Mathf.RoundToInt(cellSize), MinCellSize, MaxCellSize);

    protected override void DrawToolbar(UIBranch row)
    {
        row.Slider(_cellSize, v => _cellSize = v, MinCellSize, MaxCellSize, CellSizeStep);
    }

    protected override void DrawContent(UIBranch area, IReadOnlyList<T> view)
    {
        // AlignContent: without it the wrapped lines are stretched over the height, which spaces them out.
        area.Div(items =>
        {
            foreach (var item in view)
                items.Div(draw: r => DrawCell(r, item), style: Box().Width(_cellSize).Height(_cellSize));
        }, style: Row().OverflowYScroll().FlexWrap().Flex1().MinHeight(0f).Gap(GenUI.GapTiny).JustifyStart()
            .ItemsStart().AlignContent(TaffyAlignContent.FlexStart));
    }

    private void DrawCell(Rect r, T item)
    {
        if (IsHighlighted(item)) Widgets.DrawHighlightSelected(r);
        else Widgets.DrawLightHighlight(r);
        Widgets.DrawHighlightIfMouseover(r);
        MouseoverSounds.DoRegion(r);

        drawItem(r, item);

        if (Mouse.IsOver(r)) OnRowHover(r, item);
        if (Widgets.ButtonInvisible(r)) Select(item);
    }
}
