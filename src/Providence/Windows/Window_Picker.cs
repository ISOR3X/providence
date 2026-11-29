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
///     with the number of rows shown and Apply. Closing the window without Apply counts as cancelling; a click
///     outside does not close it.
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
/// <param name="draft">
///     Makes this a picker of any number of rows: rows are toggled into the draft, and Apply makes its changes
///     instead of calling <paramref name="onApply" />. Its issues are listed in a popover over the footer, where
///     clicking one selects its row.
/// </param>
/// <param name="summarySlot">
///     Shown in the footer, left of the buttons, in place of the "Selected: …" and "Current: …" labels.
/// </param>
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
    Func<T, string?>? rowTooltip = null,
    IPickerDraft<T>? draft = null,
    Action<UIBranch>? summarySlot = null) : OwnedWindow(owner)
{
    private const float FiltersWidth = 180f;
    private const float MinFiltersWidth = 120f;
    private const float MaxFiltersWidth = 360f;
    private const float SearchWidth = 200f;
    private static readonly Style NoPadding = Box().Padding(0f);

    // Hangs above the issues button, centred on it: with no inset from either side, the button's column places it.
    private static readonly Style IssuesStyle = Column(GenUI.GapTiny).Absolute()
        .InsetBottom(UIUtility.ButtonHeight + GenUI.GapTiny).Width(360f).MaxHeight(180f)
        .Padding(GenUI.GapTiny).OverflowYAuto();

    private static readonly Style IssueStyle = Box().WidthFull().Shrink(0f).Padding(2f);

    protected override Style? ContentStyle => NoPadding;

    private readonly IReadOnlyList<RowFilter<T>> _filters = filters ?? [];
    private bool _applied;
    private bool _hasSelection;
    private bool _issuesOpen;
    private Rect _issuesButton;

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
        // A stray click would throw away what was chosen.
        closeOnClickedOutside = false;
        if (draft != null) draft.Changed += MarkViewDirty;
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
            foreach (var filter in _filters) filter.DrawFilter(panel);
        }, style: FilterStyles.Get(Mathf.RoundToInt(_filtersWidth)));

        b.Splitter(_filtersWidth, w => _filtersWidth = w, MinFiltersWidth, MaxFiltersWidth);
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
                        if (summarySlot != null)
                            b5.Div(summarySlot, style: Row(GenUI.Gap).ItemsCenter().Flex1().MinWidth(0f));
                        else
                            DrawLabels(b5);
                        if (draft != null) DrawIssues(b5, draft.Issues);

                        b5.Button("Cancel", size: ComponentSize.Default, onClick: _ => Close(),
                            style: Box().PadX(GenUI.Gap));
                        var canApply = draft?.HasChanges ?? _hasSelection;
                        b5.Button("Apply", size: ComponentSize.Default, disabled: !canApply,
                            onClick: _ =>
                            {
                                if (!(draft?.HasChanges ?? _hasSelection)) return;
                                _applied = true;
                                if (draft != null) draft.Apply();
                                else onApply?.Invoke(_selected!);
                                if (closeOnApply) Close();
                            }, style: Box());
                    }, style: Row(GenUI.GapTiny).ItemsCenter().WidthFull());
                }, style: Column(GenUI.GapTiny).WidthFull().Padding(GenUI.GapTiny));
            }, style: Column().HeightFull().Flex1());
        }, draw: CloseIssuesOnPress, style: Row().HeightFull());
    }

    // A button with the number of issues, while there are any, that opens the list of them.
    private void DrawIssues(UIBranch b, IReadOnlyList<PickerIssue<T>> issues)
    {
        if (issues.Count == 0)
        {
            _issuesOpen = false;
            return;
        }

        b.Div(anchor =>
        {
            var count = issues.Count == 1 ? "1 issue" : $"{issues.Count} issues";
            anchor.Button($"{count}", color: ComponentColor.Warning, variant: ComponentVariant.Ghost,
                onClick: _ => _issuesOpen = !_issuesOpen, style: Box().PadX(GenUI.Gap));
            if (!_issuesOpen) return;

            anchor.Div(popover =>
                {
                    for (var i = 0; i < issues.Count; i++) DrawIssue(popover, issues[i], i);
                }, draw: r => Widgets.DrawBoxSolidWithOutline(r, ProfilerGui.WindowBackground, ProfilerGui.Divider),
                style: IssuesStyle).Overlay();
        }, draw: r => _issuesButton = r, style: Column().ItemsCenter());
    }

    private void DrawIssue(UIBranch b, PickerIssue<T> issue, int index)
    {
        var color = issue.Limit ? ComponentColor.Warning : ComponentColor.Error;
        var row = issue.Row;
        var line = b.Div(content => content.Text(issue.Text, Box().TextColor(color.ToColor())), draw: r =>
            {
                if (row == null) return;
                Widgets.DrawHighlightIfMouseover(r);
                MouseoverSounds.DoRegion(r);
            }, style: IssueStyle, id: $"issue{index}");
        if (row == null) return;

        // To the top of the content, as the popover covers the bottom of it.
        line.OnClick(_ =>
        {
            Select(row);
            Reveal(row, true);
        });
    }

    // A press anywhere else closes the list of issues, and still does what it does there; the button closes it
    // itself. Run before anything in the window can use the press, and a press on the list is hidden from what is
    // under it, so this never sees one.
    private void CloseIssuesOnPress(Rect window)
    {
        var e = Event.current;
        if (e.type == EventType.MouseDown && !_issuesButton.Contains(e.mousePosition)) _issuesOpen = false;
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
                    }, placeholder: "Search", autoFocus: true,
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

    /// <summary>The draft rows are toggled into; null for a picker of one row.</summary>
    protected IPickerDraft<T>? Draft => draft;

    /// <summary>Selects a row from outside the content, and scrolls to it if the filters let it show.</summary>
    public void Focus(T row)
    {
        Select(row);
        Reveal(row, false);
    }

    /// <summary>
    ///     Scrolls the content to a row, for content that can: to the top, or else only as far as it takes.
    /// </summary>
    protected virtual void Reveal(T row, bool toTop)
    {
    }

    /// <summary>The tooltip of a row, for the table or grid to put on it.</summary>
    protected Func<T, string?>? RowTooltip => rowTooltip;

    protected void OnRowHover(Rect rect, T row)
    {
        onRowHover?.Invoke(rect, row);
    }
}