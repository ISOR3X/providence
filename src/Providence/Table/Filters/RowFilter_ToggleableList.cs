using Providence.Components;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A list of options to switch on and off, with a search box. A row passes if it has at least one option that is
///     switched on, and rows without options pass while "None" is on.
/// </summary>
public abstract class RowFilter_ToggleableList<T, K> : RowFilter<T> where K : class where T : class
{
    private readonly HashSet<K> _disabledOptions = [];
    private readonly Func<K, string> _searchProjection;
    private readonly string _title;
    private bool _noneDisabled;

    private string _searchText = "";
    protected List<K> allOptions;

    protected RowFilter_ToggleableList(string title, Func<K, string> searchProjection, List<K> options)
    {
        _title = title;
        _searchProjection = searchProjection;
        allOptions = options;
    }

    protected abstract IReadOnlyList<K>? GetOptions(T row);

    public override bool Passes(T row)
    {
        var options = GetOptions(row);
        if (options == null) return !_noneDisabled;
        return _disabledOptions.Count == 0 || options.Any(c => !_disabledOptions.Contains(c));
    }

    public override void DrawFilter(UIBranch b)
    {
        // Filters of one window share their call sites, so each needs an id of its own or they share state.
        b.Collapsible(_title, col =>
        {
            col.Div(
                row =>
                {
                    row.Input(_searchText, value => _searchText = value, size: ComponentSize.Small,
                        placeholder: "Search", style: Box().Grow(), id: _title + "_search");
                }, style: Box().Gap(GenUI.GapTiny));

            // null stands for the "None" entry pinned at the top
            var filtered = new List<K?> { null };
            filtered.AddRange(allOptions
                .Where(c => _searchText.NullOrEmpty() ||
                            _searchProjection(c).Contains(_searchText, StringComparison.OrdinalIgnoreCase)));

            // The checkboxes are drawn by the rows themselves, so the rows have no content.
            var optionHeight = Text.LineHeightOf(GameFont.Tiny);
            col.List(filtered, DrawOption, itemHeight: optionHeight, style: Void.Components.Components.ListMaxItems(6, optionHeight),
                id: _title + "_list");

            col.Div(row =>
            {
                row.Button("Enable all", variant: ComponentVariant.Soft, size: ComponentSize.Small, block: true,
                    onClick: _ =>
                    {
                        _disabledOptions.Clear();
                        _noneDisabled = false;
                        MarkDirty();
                    });
                row.Button("Disable all", variant: ComponentVariant.Soft, size: ComponentSize.Small, block: true,
                    onClick: _ =>
                    {
                        foreach (var c in allOptions) _disabledOptions.Add(c);
                        _noneDisabled = true;
                        MarkDirty();
                    });
            }, style: Box().Gap(GenUI.GapTiny));
        }, style: Box().GapX(0f).GapY(GenUI.GapTiny), id: _title);
    }

    private void DrawOption(UIBranch b, K? category)
    {
        var selected = category != null ? !_disabledOptions.Contains(category) : !_noneDisabled;

        void Set(bool value)
        {
            if (value == selected) return;
            if (category == null)
            {
                _noneDisabled = !value;
            }
            else
            {
                if (value) _disabledOptions.Remove(category);
                else _disabledOptions.Add(category);
            }

            MarkDirty();
        }

        // Clicking the label toggles too. The row handles the click, so the checkbox only shows the state.
        b.LabeledWidget(category != null ? _searchProjection(category) : "None",
            b2 => b2.Checkbox(selected, Set, size: ComponentSize.Small), size: ComponentSize.Small,
            labelWidth: Dimension.Auto(), onClick: () => Set(!selected),
            // A list row is a flex row, so without this the labeled widget only grows to its content.
            style: Box().WidthFull());
    }

    private void DrawOption(Rect rect, K? category)
    {
        var selected = category != null ? !_disabledOptions.Contains(category) : !_noneDisabled;
        var previous = selected;
        Widgets.CheckboxLabeled(rect, category != null ? _searchProjection(category) : "None", ref selected);

        if (previous == selected) return;
        if (category == null)
        {
            _noneDisabled = !selected;
        }
        else
        {
            if (selected) _disabledOptions.Remove(category);
            else _disabledOptions.Add(category);
        }

        MarkDirty();
    }
}