using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.TableComponent;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Picks what to drop for a bill, for the ingredients that can be made of more than one item (see
///     <see cref="BillIngredients" />).
/// </summary>
public class Window_BillIngredients : OwnedWindow
{
    private const int RowsVisible = 8;

    private readonly Bill _bill;
    private readonly ThingDef?[] _picks;
    private readonly List<int> _rows;
    private readonly List<BillIngredients.Slot> _slots;
    private readonly Thing _table;

    public Window_BillIngredients(Thing table, Bill bill, Window owner) : base(owner)
    {
        _table = table;
        _bill = bill;
        _slots = BillIngredients.Slots(bill);
        _picks = [.. _slots.Select(s => s.Options.FirstOrDefault())];
        _rows = [.. Enumerable.Range(0, _slots.Count)];
    }

    public override Vector2 InitialSize =>
        new(560f, 130f + TableHeight(Math.Min(_rows.Count, RowsVisible)));

    protected override string Title => $"Ingredients: {_bill.LabelCap}";

    public override void DoWindowContents(UIBranch b)
    {
        b.Table(_rows, GetColumns(), rowKey: i => i.ToString(), style: TableMaxRows(RowsVisible));

        b.Div(b2 =>
        {
            b2.Button("Cancel", size: ComponentSize.Large, onClick: _ => Close(),
                style: Box().PX(GenUI.GapWide).MR(Dimension.Auto()));
            b2.Button("Drop items", size: ComponentSize.Large, disabled: _picks.Any(p => p == null),
                onClick: _ => Drop(), style: Box().PX(GenUI.GapWide));
        }, style: Row(GenUI.GapTiny).WFull().MT(Dimension.Auto()));
    }

    private IReadOnlyList<TableColumn<int>> GetColumns()
    {
        return
        [
            TableColumn<int>.Text("Ingredient", i => _slots[i].Label, TableColumnWidth.Fill()),
            TableColumn<int>.Text("Amount",
                i => _picks[i] is { } def ? BillIngredients.Count(_bill, _slots[i], def).ToString() : "-",
                TableColumnWidth.Fixed(70f)),
            new TableColumn<int>("Item", DrawItem) { Width = TableColumnWidth.Fixed(160f) }
        ];
    }

    private void DrawItem(UIBranch cell, int i)
    {
        var options = _slots[i].Options;
        if (_picks[i] is not { } picked)
        {
            cell.Text("Nothing allowed", Box().TextColor(ColorLibrary.RedReadable));
        }
        else if (options.Count == 1)
        {
            cell.Icon(picked.uiIcon, picked.uiIconColor, ComponentSize.Small);
            cell.Text(picked.LabelCap);
        }
        else
        {
            cell.Button(picked.LabelCap, picked.uiIcon, picked.uiIconColor, size: ComponentSize.Small,
                onClick: _ => Find.WindowStack.Add(new FloatMenu([
                    .. options.Select(d => new FloatMenuOption(d.LabelCap, () => _picks[i] = d, d))
                ])), style: Box().Flex1(), id: "item");
        }
    }

    private void Drop()
    {
        // The game goes on behind the window, so the table may be gone or the bill deleted by now.
        if (_table.Spawned && !_bill.DeletedOrDereferenced)
            BillIngredients.Drop(_table, _bill, [.. _picks.Select(p => p!)]);
        Close();
    }
}