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
///     with the number of rows shown and Reset and Apply. Closing the window any other way counts as cancelling.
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
///     Called to undo what <paramref name="onPreview" /> did: on Reset, and when the window closes without Apply.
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

    public override void DoWindowContents(UIBranch b)
    {
        if (_viewDirty) RebuildView();

        // Top to bottom: the main area (filters | content and toolbar), details across the width, footer.
        b.Div(root =>
        {
            // Flex1: takes what the footer leaves.
            root.Div(main =>
            {
                if (_filters.Count > 0)
                    main.Div(panel =>
                    {
                        foreach (var filter in _filters) filter.DrawFilter(panel);
                    }, style: Column().Width(FiltersWidth).FlexNone());

                main.Div(content =>
                {
                    DrawContent(content, _view);
                    DrawToolbarRow(content);
                }, style: Column(GenUI.GapTiny).Flex1().MinSize(0f));
            }, style: Row(GenUI.Gap).Flex1().MinHeight(0f));

            // Across the whole window, under the filters as well.
            if (detailsSlot != null)
                root.Div(details => detailsSlot(details, current != null ? current() : default, _hasSelection ? _selected : default),
                    style: Row(GenUI.Gap).ItemsCenter().WidthFull().FlexNone());

            DrawFooter(root);
        }, style: Column(GenUI.GapTiny).Flex1().MinHeight(0f));
    }

    private void DrawToolbarRow(UIBranch root)
    {
        root.Div(bar =>
        {
            // The subclass's controls at the left, the search box at the right.
            bar.Div(DrawToolbar, style: Row(GenUI.Gap).ItemsCenter().FlexNone());

            if (searchText != null)
                bar.Input(_query, v =>
                {
                    _query = v;
                    MarkViewDirty();
                }, placeholder: "Search",
                    style: Box().Width(SearchWidth).FlexNone().MarginLeft(Dimension.Auto()));
        }, style: Row(GenUI.Gap).ItemsCenter().WidthFull().FlexNone());
    }

    private void DrawFooter(UIBranch root)
    {
        root.Div(bar =>
        {
            bar.Text($"{_view.Count} of {rows.Count}".Colorize(ColoredText.SubtleGrayColor));

            bar.Div(buttons =>
            {
                // Reset puts the original back and drops the selection, but keeps the window open.
                buttons.Button("Reset", variant: ComponentVariant.Soft, disabled: !_hasSelection, onClick: _ =>
                {
                    _hasSelection = false;
                    _selected = default;
                    onRevert?.Invoke();
                });
                buttons.Button("Apply", disabled: !_hasSelection, onClick: _ =>
                {
                    if (!_hasSelection) return;
                    _applied = true;
                    onApply?.Invoke(_selected!);
                    if (closeOnApply) Close();
                });
            }, style: Row(GenUI.GapTiny).MarginLeft(Dimension.Auto()).FlexNone());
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
        MouseoverSounds.DoRegion(rect);
        onRowHover?.Invoke(rect, row);
    }
}
