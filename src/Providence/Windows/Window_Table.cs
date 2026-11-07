using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A window to pick a row from a table: the table in the middle, <see cref="RowFilter{TRow}" />s to its left, a
///     search box below it and, along the bottom, a slot for the selected row and an Add button.
///     <para>
///         The window owns the filters and the selection. The table sorts itself and searches on the text of the
///         search box; the filters narrow the rows it is given.
///     </para>
/// </summary>
public class Window_Table<T> : OwnedWindow
{
    private const float RowHeight = 30f;
    private const float FiltersWidth = 200f;
    private const float SearchWidth = 180f;

    private readonly IReadOnlyList<TableColumn<T>> _columns;
    private readonly IReadOnlyList<RowFilter<T>> _filters;
    private readonly Action<T>? _onAdd;
    private readonly Action<Rect, T>? _onRowHover;
    private readonly IReadOnlyList<T> _rows;
    private readonly Func<T, string>? _searchText;
    private readonly Action<UIBranch, T?>? _selectedItemSlot;

    private string _query = "";
    private bool _hasSelection;
    private T? _selected;

    // The rows that pass the filters. A new list whenever a filter changes: the table remembers its own sorted and
    // searched rows for as long as it is given the same list.
    private IReadOnlyList<T> _view;
    private bool _viewDirty = true;

    /// <param name="rows">Everything that can be picked, before filtering.</param>
    /// <param name="columns">
    ///     The columns. A column with a <see cref="TableColumn{TRow}.Sort" /> can be sorted by clicking its header.
    /// </param>
    /// <param name="owner">The window this one belongs to; it closes along with it.</param>
    /// <param name="filters">Shown in a panel to the left of the table.</param>
    /// <param name="searchText">
    ///     The text of a row that the search box looks in. Without it there is no search box.
    /// </param>
    /// <param name="onAdd">Called with the selected row when Add is clicked, which needs a selection.</param>
    /// <param name="selectedItemSlot">Shown in the bottom bar, next to Add. Gets the selected row, if there is one.</param>
    /// <param name="onRowHover">Called every frame the mouse is over a row, for tooltips.</param>
    public Window_Table(IReadOnlyList<T> rows, IReadOnlyList<TableColumn<T>> columns, Window owner,
        IReadOnlyList<RowFilter<T>>? filters = null, Func<T, string>? searchText = null, Action<T>? onAdd = null,
        Action<UIBranch, T?>? selectedItemSlot = null, Action<Rect, T>? onRowHover = null) : base(owner)
    {
        _rows = rows;
        _view = rows;
        _columns = columns;
        _filters = filters ?? [];
        _searchText = searchText;
        _onAdd = onAdd;
        _selectedItemSlot = selectedItemSlot;
        _onRowHover = onRowHover;
    }

    public override Vector2 InitialSize => Page.StandardSize - new Vector2(128f, 128f);

    protected override string Title => "Table";

    public override void PreOpen()
    {
        base.PreOpen();
        foreach (var filter in _filters) filter.Setup(_rows, MarkViewDirty);
    }

    public override void PostClose()
    {
        base.PostClose();
        _tree.Dispose();
    }

    public override void DoWindowContents(UIBranch b)
    {
        if (_viewDirty) RebuildView();

        b.Div(main =>
        {
            if (_filters.Count > 0)
                main.Div(panel =>
                {
                    foreach (var filter in _filters) filter.DrawFilter(panel);
                }, style: Column().Width(FiltersWidth).FlexNone());

            main.Div(area =>
            {
                area.Table(_view, _columns, RowHeight, highlightRow: IsSelected, onRowClick: Select,
                    onRowHover: OnRowHover, sortable: true, searchText: _searchText,
                    filter: _query, style: Box().Flex1().MinHeight(0f));

                if (_searchText != null)
                    area.Input(_query, v => _query = v, placeholder: "Search",
                        style: Box().Width(SearchWidth).FlexNone().SelfEnd());
            }, style: Column(GenUI.GapTiny).FlexAuto().MinSize(0f));
            // Flex1: takes what the bottom bar leaves, whatever the height of the table's rows is.
        }, style: Row(GenUI.Gap).Flex1().MinHeight(0f));

        if (_selectedItemSlot != null || _onAdd != null)
            b.Div(bar =>
            {
                _selectedItemSlot?.Invoke(bar, _hasSelection ? _selected : default);
                bar.Button("Apply", size: ComponentSize.Large, disabled: !_hasSelection,
                    onClick: _ =>
                    {
                        if (_hasSelection) _onAdd?.Invoke(_selected!);
                    });
            }, style: Row().JustifyBetween().ItemsCenter().FlexNone());

    }

    private void RebuildView()
    {
        _viewDirty = false;

        // A new list, so the table notices and a tree built from the old one is not changed under it.
        _view = _filters.Count == 0 ? _rows : [.. _rows.Where(row => _filters.All(filter => filter.Passes(row)))];
    }

    private void MarkViewDirty()
    {
        _viewDirty = true;
    }

    private bool IsSelected(T row)
    {
        return _hasSelection && EqualityComparer<T>.Default.Equals(row, _selected!);
    }

    private void Select(T row)
    {
        _selected = row;
        _hasSelection = true;
        SoundDefOf.Click.PlayOneShotOnCamera();
    }

    private void OnRowHover(Rect rect, T row)
    {
        MouseoverSounds.DoRegion(rect);
        _onRowHover?.Invoke(rect, row);
    }
}
