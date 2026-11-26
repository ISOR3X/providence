using Providence.Components;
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
public class Window_Grid<T>(
    IReadOnlyList<T> rows,
    Action<Rect, T> drawItem,
    Window owner,
    string title = "Grid",
    IReadOnlyList<RowFilter<T>>? filters = null,
    Func<T, string>? searchText = null,
    Func<T?>? current = null,
    Action<UIBranch, T?, T?>? detailsSlot = null,
    Action<Rect, T>? onRowHover = null,
    Action<T>? onPreview = null,
    Action<T>? onApply = null,
    Action? onRevert = null,
    bool closeOnApply = true,
    int cellSize = 67,
    Func<T, string>? rowLabel = null,
    Func<string>? noCurrentLabel = null,
    Func<T, string?>? rowTooltip = null)
    : Window_Picker<T>(rows, owner, title, filters, searchText, current, detailsSlot, onRowHover, onPreview, onApply,
        onRevert, closeOnApply, rowLabel, noCurrentLabel, rowTooltip)
{
    private const int MinCellSize = 32;
    private const int MaxCellSize = 128;

    private int _cellSize = cellSize;

    protected override void DrawSettings(UIBranch b)
    {
        b.LabeledWidget("Grid scale", b2 => b2.InputNumber(_cellSize, v => _cellSize = v, MinCellSize, MaxCellSize));
    }

    protected override void DrawContent(UIBranch area, IReadOnlyList<T> view)
    {
        // AlignContent: without it the wrapped lines are stretched over the height, which spaces them out.
        area.Div(items =>
        {
            foreach (var item in view)
            {
                var cell = items.Div(draw: r => DrawCell(r, item), style: Box().Width(_cellSize).Height(_cellSize))
                    .OnClick(_ => Select(item)).OnHover(r => OnRowHover(r, item));
                if (RowTooltip is { } tooltip) cell.Tooltip(() => tooltip(item));
            }
        }, style: Row().OverflowYAuto().FlexWrap().Flex1().MinHeight(0f).Gap(GenUI.GapTiny).JustifyStart()
            .ItemsStart().AlignContent(TaffyAlignContent.FlexStart));
    }

    private void DrawCell(Rect r, T item)
    {
        if (IsHighlighted(item)) Widgets.DrawHighlightSelected(r);
        else Widgets.DrawLightHighlight(r);
        Widgets.DrawHighlightIfMouseover(r);
        MouseoverSounds.DoRegion(r);

        drawItem(r, item);
    }
}