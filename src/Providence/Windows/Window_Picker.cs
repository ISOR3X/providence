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
///     A window to pick a row from a collection: <see cref="RowFilter{TRow}" />s to the left, the content (drawn by
///     the subclass) in the middle with a search box below it and, along the bottom, a slot for the selected row and
///     an Apply button.
///     <para>
///         The window owns the filters, the search query and the selection. Filters and search together narrow the
///         rows to <c>view</c>, which is what the subclass is given to draw.
///     </para>
/// </summary>
/// <param name="rows">Everything that can be picked, before filtering.</param>
/// <param name="owner">The window this one belongs to; it closes along with it.</param>
/// <param name="filters">Shown in a panel to the left of the content.</param>
/// <param name="searchText">
///     The text of a row that the search box looks in. Without it there is no search box.
/// </param>
/// <param name="onAdd">Called with the selected row when Apply is clicked, which needs a selection.</param>
/// <param name="selectedItemSlot">Shown in the bottom bar, next to Apply. Gets the selected row, if there is one.</param>
/// <param name="onRowHover">Called every frame the mouse is over a row, for tooltips.</param>
/// <param name="onSelect">Called with a row when it is clicked, for a live preview before Apply.</param>
/// <param name="onCancel">Called when the window closes without Apply, to undo what onSelect previewed.</param>
public abstract class Window_Picker<T>(IReadOnlyList<T> rows, Window owner,
    IReadOnlyList<RowFilter<T>>? filters = null, Func<T, string>? searchText = null, Action<T>? onAdd = null,
    Action<UIBranch, T?>? selectedItemSlot = null, Action<Rect, T>? onRowHover = null, Action<T>? onSelect = null,
    Action? onCancel = null) : OwnedWindow(owner)
{
    private readonly IReadOnlyList<RowFilter<T>> _filters = filters ?? [];
    private bool _applied;
    private bool _hasSelection;

    private string _query = "";
    private T? _selected;

    // The rows that pass the filters and the search. A new list whenever either changes: a table remembers its own
    // sorted rows for as long as it is given the same list.
    // Dirty from the start, so it is built before the first frame draws it.
    private IReadOnlyList<T> _view = [];
    private bool _viewDirty = true;

    public override Vector2 InitialSize => Page.StandardSize - new Vector2(128f, 128f);

    public override void PreOpen()
    {
        base.PreOpen();
        foreach (var filter in _filters) filter.Setup(rows, MarkViewDirty);
    }

    public override void PostClose()
    {
        base.PostClose();
        _tree.Dispose();
        // Every way of closing lands here (X, Escape, click outside, the owner closing), so all of them undo.
        if (!_applied) onCancel?.Invoke();
    }

    /// <summary>Whether Apply also closes the window.</summary>
    protected virtual bool CloseOnApply => false;

    /// <summary>Draws the rows that pass the filters and the search into <paramref name="area" />.</summary>
    protected abstract void DrawContent(UIBranch area, IReadOnlyList<T> view);

    /// <summary>
    ///     Adds controls to the row below the content, to the left of the search box. Nothing by default.
    /// </summary>
    protected virtual void DrawToolbar(UIBranch row)
    {
    }

    public override void DoWindowContents(UIBranch b)
    {
        if (_viewDirty) RebuildView();

        b.Div(b2 =>
        {
            // Side panel
            b2.Div(b3 =>
            {
                if (_filters.Count > 0)
                    b3.Div(b4 =>
                    {
                        foreach (var filter in _filters) filter.DrawFilter(b4);
                    }, style: Column().Flex1());

                selectedItemSlot?.Invoke(b3, _hasSelection ? _selected : default);
            }, style: Column().Width(200f).FlexNone());


            b2.Div(b3 =>
                {
                    DrawContent(b3, _view);

                    b3.Div(b4 =>
                    {
                        DrawToolbar(b4);

                        if (searchText != null)
                            b4.Input(_query, v =>
                            {
                                _query = v;
                                MarkViewDirty();
                            }, placeholder: "Search",
                                style: Box().Width(180f).FlexNone().MarginLeft(Dimension.Auto()));
                    }, style: Row(GenUI.Gap).ItemsCenter().WidthFull().FlexNone());
                    if (onAdd != null)
                        b3.Button("Apply", size: ComponentSize.Large, disabled: !_hasSelection,
                            onClick: _ =>
                            {
                                if (!_hasSelection) return;
                                _applied = true;
                                onAdd?.Invoke(_selected!);
                                if (CloseOnApply) Close();
                            }, style: Box().MarginLeft(Dimension.Auto()));

                }, style: Column(GenUI.GapTiny).FlexAuto().MinSize(0f));
            // Flex1: takes what the bottom bar leaves, whatever the height of the content is.
        }, style: Row(GenUI.Gap).Flex1().MinHeight(0f));
    }

    private void RebuildView()
    {
        _viewDirty = false;

        var searching = searchText != null && !_query.NullOrEmpty();
        if (_filters.Count == 0 && !searching)
        {
            _view = rows;
            return;
        }

        // A new list, so a tree built from the old one is not changed under it. `rows` stays the unfiltered source.
        _view =
        [
            .. rows.Where(row => _filters.All(filter => filter.Passes(row)) &&
                                 (!searching || searchText!(row)?.IndexOf(_query, StringComparison.OrdinalIgnoreCase) >= 0))
        ];
    }

    private void MarkViewDirty()
    {
        _viewDirty = true;
    }

    protected bool IsSelected(T row)
    {
        return _hasSelection && EqualityComparer<T>.Default.Equals(row, _selected!);
    }

    protected void Select(T row)
    {
        _selected = row;
        _hasSelection = true;
        SoundDefOf.Click.PlayOneShotOnCamera();
        onSelect?.Invoke(row);
    }

    protected void OnRowHover(Rect rect, T row)
    {
        MouseoverSounds.DoRegion(rect);
        onRowHover?.Invoke(rect, row);
    }
}
