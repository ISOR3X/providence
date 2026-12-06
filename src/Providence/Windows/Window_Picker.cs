using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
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
///     Shown in the strip across the bottom, under the labels and above the buttons: for extra widgets or a preview.
///     Gets the current row and the selected row, if there are any.
/// </param>
/// <param name="rowLabel">
///     Names a row in the "Selected: …" and "Current: …" labels above the details. Defaults to
///     <paramref name="searchText" />. "Current" is only shown when there is a <paramref name="current" />, as
///     for a picker that replaces something rather than adds.
/// </param>
/// <param name="noCurrentLabel">What "Current" says when <paramref name="current" /> returns nothing; "None" by default.</param>
/// <param name="onRowHover">Called on every repaint while the mouse is over a row.</param>
/// <param name="rowTooltip">The tooltip of a row.</param>
/// <param name="onPreview">Called with a row when it is clicked, to show its effect before Apply.</param>
/// <param name="onApply">Called with the selected row when Apply is clicked, which needs a selection.</param>
/// <param name="onRevert">
///     Called to undo what <paramref name="onPreview" /> did, when the window closes without Apply.
/// </param>
/// <param name="closeOnApply">Whether the window closes when Apply is clicked.</param>
public abstract class Window_Picker<T>(
    IReadOnlyList<T> rows,
    Window owner,
    string title,
    IReadOnlyList<RowFilter<T>>? filters = null,
    Func<T, string>? searchText = null,
    Func<T?>? current = null,
    Action<UIBranch, T?, T?>? detailsSlot = null,
    Action<Rect, T>? onRowHover = null,
    Action<T>? onPreview = null,
    Action<T>? onApply = null,
    Action? onRevert = null,
    bool closeOnApply = true,
    Func<T, string>? rowLabel = null,
    Func<string>? noCurrentLabel = null,
    Func<T, string?>? rowTooltip = null) : OwnedWindow(owner)
{
    private const float FiltersWidth = 180f;
    private const float MinFiltersWidth = 120f;
    private const float MaxFiltersWidth = 360f;
    private const float SearchWidth = 200f;
    private static readonly Style NoPadding = Box().Padding(0f);

    protected override Style? ContentStyle => NoPadding;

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
    protected override string Title => title;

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

    private static bool _sidebarOpen = true;

    /// <summary>The filter panel's width, dragged with the splitter on its right.</summary>
    private float _filtersWidth = FiltersWidth;

    // Keyed on whole pixels: every width dragged through registers a style, and styles are never freed.
    private static readonly StyleCache<int> FilterStyles = new(width =>
        Column(GenUI.GapTiny).Width(width).FlexNone().OverflowYAuto().Padding(GenUI.GapTiny));

    /// <summary>Draws the rows that pass the filters and the search into <paramref name="area" />.</summary>
    protected abstract void DrawContent(UIBranch area, IReadOnlyList<T> view);

    private void DrawFilters(UIBranch b)
    {
        if (_filters.Count == 0) return;

        b.Div(panel =>
        {
            foreach (var filter in _filters)
            {
                filter.DrawFilter(panel);
                panel.Div().Height(1f).Paint(r =>
                {
                    ProfilerGui.Fill(r,ProfilerGui.Divider);
                });
            }
        }, style: FilterStyles.Get(Mathf.RoundToInt(_filtersWidth)));

        b.Splitter(_filtersWidth, w => _filtersWidth = w, 180f, 240f);
    }

    protected override void DoTitleBarLeadingButtons(UIBranch b)
    {
        if (_filters.Count == 0) return;
        b.PanelToggle(PanelSide.Left, _sidebarOpen, open => _sidebarOpen = open)
            .Tooltip(() => _sidebarOpen ? "Hide the filters" : "Show the filters");
    }

    /// <summary>
    ///     "Selected: …", and above it "Current: …" for a picker that replaces something. A row is named by
    ///     <c>rowLabel</c>, or else by its search text; with neither there are no labels.
    /// </summary>
    private void DrawLabels(UIBranch b)
    {
        var label = rowLabel ?? searchText;
        if (label == null) return;

        string? currentText = null;
        if (current != null)
        {
            var value = current();
            currentText = value != null ? label(value) : noCurrentLabel?.Invoke() ?? "None";
        }

        var selectedText = _hasSelection ? label(_selected!) : null;

        // Takes the room the buttons leave; a name that is still too long is cut off, and shown whole in a tooltip.
        b.Div(b2 =>
        {
            if (currentText != null)
                b2.Text($"{"Current:".Colorize(ColoredText.SubtleGrayColor)} {currentText}",
                    Box().NoWrap());

            b2.Text($"{"Selected:".Colorize(ColoredText.SubtleGrayColor)} {selectedText ?? "None"}",
                Box().NoWrap());
        }, style: Column().Flex1().MinWidth(0f)).Tooltip(() =>
        {
            var tip = selectedText ?? "";
            if (currentText != null) tip = $"Current: {currentText}\nSelected: {selectedText ?? "None"}";
            return tip.Length > 0 ? tip : null;
        });
    }

    public override void DoWindowContents(UIBranch b)
    {
        if (_viewDirty) RebuildView();

        b.Div(b2 =>
        {
            if (_sidebarOpen) DrawFilters(b2);

            b2.Div(b3 =>
            {
                b3.Div(b4 =>
                {
                    DrawContent(b4, _view);
                    DrawToolbarRow(b4);
                    DrawChips(b4);
                }, style: Column(GenUI.GapTiny).WidthFull().Flex1().MinHeight(0).Padding(GenUI.GapTiny));

                b3.Div(draw: r => { ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider); },
                    style: Box().Height(1f));

                b3.Div(b4 =>
                {
                    if (detailsSlot != null)
                        b4.Div(
                            details => detailsSlot(details, current != null ? current() : default,
                                _hasSelection ? _selected : default), style: Column());

                    b4.Div(b5 =>
                    {
                        DrawLabels(b5);

                        b5.Button("Cancel", size: ComponentSize.Default, onClick: _ => Close(),
                            style: Box().PadX(GenUI.Gap));
                        b5.Button("Apply", size: ComponentSize.Default, disabled: !_hasSelection, onClick: _ =>
                        {
                            if (!_hasSelection) return;
                            _applied = true;
                            onApply?.Invoke(_selected!);
                            if (closeOnApply) Close();
                        }, style: Box());
                    }, style: Row(GenUI.GapTiny).ItemsCenter().WidthFull());
                }, style: Column(GenUI.GapTiny).WidthFull().Padding(GenUI.GapTiny));
            }, style: Column().HeightFull().Flex1());
        }, style: Row().HeightFull());
    }

    /// <summary>
    ///     One chip per filter that is not in its default state, above the content, so what narrows the rows can be
    ///     seen and undone without opening the panel. Nothing is drawn while every filter is at its default.
    /// </summary>
    private void DrawChips(UIBranch b)
    {
        var active = _filters.Where(f => f.Chip != null).ToList();
        if (active.Count == 0) return;

        b.Div(strip =>
        {
            foreach (var filter in active)
            {
                var chip = filter.Chip!.Value;
                var node = strip.Chip(chip.Text, onClose: _ => filter.Reset(), size: ComponentSize.Small);
                if (chip.Tooltip != null) node.Tooltip(() => chip.Tooltip);
            }

            if (active.Count > 1)
                strip.Button("Clear all", variant: ComponentVariant.Ghost, size: ComponentSize.Small, onClick: _ =>
                {
                    foreach (var filter in active) filter.Reset();
                });
        }, style: Row().FlexWrap().ItemsCenter().WidthFull().FlexNone().Gap(GenUI.GapTiny).JustifyStart()
            .AlignContent(TaffyAlignContent.FlexStart));
    }

    private void DrawToolbarRow(UIBranch root)
    {
        root.Div(bar =>
        {
            bar.Text($"{_view.Count} of {rows.Count}".Colorize(ColoredText.SubtleGrayColor)).Font(GameFont.Tiny);

            if (searchText != null)
                bar.Search(_query, v =>
                    {
                        _query = v;
                        MarkViewDirty();
                    }, autoFocus: true).MarginLeft(Dimension.Auto());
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
                                 (!searching || searchText!(row)?.IndexOf(_query, StringComparison.OrdinalIgnoreCase) >=
                                     0))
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

    /// <summary>The tooltip of a row, for the table or grid to put on it.</summary>
    protected Func<T, string?>? RowTooltip => rowTooltip;

    protected void OnRowHover(Rect rect, T row)
    {
        onRowHover?.Invoke(rect, row);
    }
}