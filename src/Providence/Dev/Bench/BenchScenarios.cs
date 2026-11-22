using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence.Bench;

/// <summary>One thing to draw on every IMGUI event, in the same shape in both implementations.</summary>
internal interface IBenchScenario : IDisposable
{
    void Run(Rect rect);
}

/// <summary>A grid of text cells plus a button per row, optionally with one cell changing every frame.</summary>
internal sealed record BenchCase(string Name, int Rows, int Cols, bool Churn)
{
    public const float RowHeight = 24f;
    public const float ButtonWidth = 70f;

    public string[][] CreateCells()
    {
        var cells = new string[Rows][];
        for (var r = 0; r < Rows; r++)
        {
            cells[r] = new string[Cols];
            for (var c = 0; c < Cols; c++) cells[r][c] = $"Row {r}, column {c}";
        }

        return cells;
    }

    public void Churned(string[][] cells, int frame)
    {
        if (Churn) cells[Rows / 2][Cols / 2] = $"Changed in frame {frame}";
    }
}

/// <summary>The grid drawn the way vanilla code does: rects computed by hand, Widgets for everything.</summary>
internal sealed class VanillaScenario(BenchCase benchCase, string[][] cells) : IBenchScenario
{
    public void Run(Rect rect)
    {
        var cellWidth = (rect.width - BenchCase.ButtonWidth) / benchCase.Cols;
        var previous = Text.Font;
        Text.Font = GameFont.Tiny;
        for (var r = 0; r < benchCase.Rows; r++)
        {
            var y = rect.y + r * BenchCase.RowHeight;
            for (var c = 0; c < benchCase.Cols; c++)
                Widgets.Label(new Rect(rect.x + c * cellWidth, y, cellWidth, BenchCase.RowHeight), cells[r][c]);
            Widgets.ButtonText(
                new Rect(rect.x + benchCase.Cols * cellWidth, y + 2f, BenchCase.ButtonWidth - 4f,
                    BenchCase.RowHeight - 4f), "Pick");
        }

        Text.Font = previous;
    }

    public void Dispose()
    {
    }
}

/// <summary>The same grid as a Void tree, rebuilt every frame the way a Window would.</summary>
internal sealed class VoidScenario(BenchCase benchCase, string[][] cells) : IBenchScenario
{
    private static readonly Style RowStyle = Box().Flex().WidthFull().Height(BenchCase.RowHeight).Shrink(0f);
    private static readonly Style CellStyle = Box().Grow().FlexBasis(0f).MinWidth(0f).Font(GameFont.Tiny);

    private readonly UITree _tree = new();

    public void Run(Rect rect)
    {
        _tree.Build(b =>
        {
            for (var r = 0; r < benchCase.Rows; r++)
            {
                var row = cells[r];
                b.Div(rowBranch =>
                {
                    foreach (var text in row) rowBranch.Text(text, CellStyle);
                    rowBranch.Button("Pick", size: ComponentSize.Small, onClick: _ => { });
                }, style: RowStyle);
            }
        }, Column(0f).SizeFull());
        _tree.Draw(rect);
    }

    public void Dispose()
    {
        _tree.Dispose();
    }
}
