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
///     A window to pick a row from a collection: <see cref="RowFilter{TRow}" />s on the left and, next to them, the
///     content (drawn by the subclass) with under it a toolbar (the subclass's controls at the left, the search box
///     at the right). Under all of that, across the whole window, a details strip for the selected row, and a footer
///     with the number of rows shown and Apply. Closing the window without Apply counts as cancelling.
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
/// <param name="title">The title of the window.</param>
/// <param name="current">
///     The row that is current, if any. It is highlighted until another row is selected, and given to
///     <paramref name="detailsSlot" />.
/// </param>
/// <param name="detailsSlot">
///     Shown in the strip across the bottom, above the buttons. Gets the current row and the selected row, if there
///     are any.
/// </param>
/// <param name="onRowHover">Called every frame the mouse is over a row, for tooltips.</param>
/// <param name="onPreview">Called with a row when it is clicked, to show its effect before Apply.</param>
/// <param name="onApply">Called with the selected row when Apply is clicked, which needs a selection.</param>
/// <param name="onRevert">
///     Called to undo what <paramref name="onPreview" /> did, when the window closes without Apply.
/// </param>
/// <param name="closeOnApply">Whether the window closes when Apply is clicked.</param>
public abstract class Window_Picker<T>(IReadOnlyList<T> rows, Window owner, string title,
    IReadOnlyList<RowFilter<T>>? filters = null, Func<T, string>? searchText = null, Func<T?>? current = null,
    Action<UIBranch, T?, T?>? detailsSlot = null, Action<Rect, T>? onRowHover = null, Action<T>? onPreview = null,
    Action<T>? onApply = null, Action? onRevert = null, bool closeOnApply = true) : OwnedWindow(owner)
{
    private const float FiltersWidth = 180f;
    private const float SearchWidth = 200f;
    private const float DetailsMinHeight = 72f;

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
        if (!_applied) onRevert?.Invoke();
    }
    protected override string Title => title;

    /// <summary>Draws the rows that pass the filters and the search into <paramref name="area" />.</summary>
    protected abstract void DrawContent(UIBranch area, IReadOnlyList<T> view);

    /// <summary>
    ///     Adds controls to the toolbar under the content, at the left, opposite the search box. Nothing by default.
    /// </summary>
    protected virtual void DrawToolbar(UIBranch row)
    {
    }

    private void DrawFilters(UIBranch b)
    {
        if (_filters.Count > 0)
            b.Div(panel =>
            {
                foreach (var filter in _filters) filter.DrawFilter(panel);
            }, style: Column(GenUI.GapTiny).Width(FiltersWidth).FlexNone().OverflowYScroll());
    }

    public override void DoWindowContents(UIBranch b)
    {
        if (_viewDirty) RebuildView();

        b.Div(b2 =>
        {
            DrawFilters(b2);
            b2.Div(b3 =>
            {
                DrawContent(b3, _view);
                DrawToolbarRow(b3);
            }, style: Column(GenUI.GapTiny).WidthFull());
            
        }, style: Row(GenUI.GapSmall).MinHeight(0f).Flex1());

        b.Div(b2 =>
        {
            b2.Div(b3 =>
            {
                if (detailsSlot != null)
                    b3.Div(details => detailsSlot(details, current != null ? current() : default, _hasSelection ? _selected : default), style: Column());
                
                b3.Div(b4 =>
                {
                    b3.Button("Cancel", size: ComponentSize.Large, onClick: _ => Close());
                    b3.Button("Apply", size: ComponentSize.Large, disabled: !_hasSelection, onClick: _ =>
                    {
                        if (!_hasSelection) return;
                        _applied = true;
                        onApply?.Invoke(_selected!);
                        if (closeOnApply) Close();
                    },style: Box().Width(200f));    
                }, style: Row().JustifyBetween().WidthFull());
            }, style: Column().WidthFull());
        }, style: Column(GenUI.GapTiny));
    }

    private void DrawToolbarRow(UIBranch root)
    {
        root.Div(bar =>
        {
            bar.Text($"{_view.Count} of {rows.Count}".Colorize(ColoredText.SubtleGrayColor));

            if (searchText != null)
                bar.Input(_query, v =>
                {
                    _query = v;
                    MarkViewDirty();
                }, placeholder: "Search",
                    style: Box().Width(SearchWidth).FlexNone().MarginLeft(Dimension.Auto()));
        }, style: Row(GenUI.Gap).ItemsCenter().WidthFull().FlexNone());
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

    private bool IsCurrent(T row)
    {
        var value = current != null ? current() : default;
        return value != null && EqualityComparer<T>.Default.Equals(row, value);
    }

    /// <summary>
    ///     Whether a row stands out in the content: the selected row, or the current one while nothing is selected.
    /// </summary>
    protected bool IsHighlighted(T row)
    {
        return _hasSelection ? IsSelected(row) : IsCurrent(row);
    }

    protected void Select(T row)
    {
        _selected = row;
        _hasSelection = true;
        SoundDefOf.Click.PlayOneShotOnCamera();
        onPreview?.Invoke(row);
    }

    protected void OnRowHover(Rect rect, T row)
    {
        onRowHover?.Invoke(rect, row);
    }
}
