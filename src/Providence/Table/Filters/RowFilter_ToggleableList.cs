using Providence.Components;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A list of options to check, with a mode: Include lets through the rows that have at least one checked option,
///     Exclude the rows that have none of them. Rows without options count as having "None". With nothing checked
///     every row passes, in either mode.
/// </summary>
public abstract class RowFilter_ToggleableList<T, K> : RowFilter<T> where K : class where T : class
{
    private const string Include = "Include";
    private const string Exclude = "Exclude";
    private static readonly string[] Modes = [Include, Exclude];

    // Names shown in the chip before the rest is folded into "+N"; the tooltip has them all.
    private const int ChipNames = 2;

    private readonly Func<K, string> _label;
    private readonly HashSet<K> _selected = [];
    private readonly string _title;
    private bool _exclude;
    private bool _noneSelected;
    protected List<K> allOptions;

    protected RowFilter_ToggleableList(string title, Func<K, string> label, List<K> options)
    {
        _title = title;
        _label = label;
        allOptions = options;
    }

    // Whether any row has no options; only then is there a "None" entry, as it would match nothing otherwise.
    private bool _hasNone;

    protected abstract IReadOnlyList<K>? GetOptions(T row);

    private protected override void Initialized(IReadOnlyList<T> allRows)
    {
        _hasNone = allRows.Any(row => GetOptions(row) == null);
    }

    public override bool Passes(T row)
    {
        if (_selected.Count == 0 && !_noneSelected) return true;

        var options = GetOptions(row);
        var hit = options == null ? _noneSelected : options.Any(_selected.Contains);
        return hit != _exclude;
    }

    public override void Reset()
    {
        if (_selected.Count == 0 && !_noneSelected && !_exclude) return;
        _selected.Clear();
        _noneSelected = false;
        _exclude = false;
        MarkDirty();
    }

    protected override FilterChip? BuildChip()
    {
        if (_selected.Count == 0 && !_noneSelected) return null;

        var names = allOptions.Where(_selected.Contains).Select(_label).ToList();
        if (_noneSelected) names.Add("None");

        var prefix = _exclude ? "not " : "";
        var shown = string.Join(", ", names.Take(ChipNames));
        var more = names.Count > ChipNames ? $" +{names.Count - ChipNames}" : "";
        return new FilterChip($"{_title}: {prefix}{shown}{more}",
            more.Length > 0 ? $"{_title}: {prefix}{string.Join(", ", names)}" : null);
    }

    public override void DrawFilter(UIBranch b)
    {
        // Filters of one window share their call sites, so each needs an id of its own or they share state.
        b.Collapsible(_title, col =>
        {
            col.Tabs(Modes, _exclude ? Exclude : Include, m => m, m =>
            {
                if ((m == Exclude) == _exclude) return;
                _exclude = m == Exclude;
                // With nothing checked the mode filters nothing, so there is nothing to refresh.
                MarkDirty();
            }, ComponentVariant.Soft, ComponentSize.Small, id: _title + "_mode");

            // null stands for the "None" entry pinned at the top, for the rows that have no options
            var entries = new List<K?>();
            if (_hasNone) entries.Add(null);
            entries.AddRange(allOptions);

            // The checkboxes are drawn by the rows themselves, so the rows have no content.
            var optionHeight = Text.LineHeightOf(GameFont.Tiny);
            col.List(entries, DrawOption, itemHeight: optionHeight,
                style: Void.Components.Components.ListMaxItems(8, optionHeight), id: _title + "_list");
        }, id: _title).GapX(0f).GapY(GenUI.GapTiny).PadX(0f);
    }

    private bool IsChecked(K? option)
    {
        return option != null ? _selected.Contains(option) : _noneSelected;
    }

    private void SetChecked(K? option, bool value)
    {
        if (value == IsChecked(option)) return;
        if (option == null) _noneSelected = value;
        else if (value) _selected.Add(option);
        else _selected.Remove(option);

        MarkDirty();
    }

    private void DrawOption(UIBranch b, K? option)
    {
        var selected = IsChecked(option);

        // Clicking the label toggles too. The row handles the click, so the checkbox only shows the state.
        b.FormField(option != null ? _label(option) : "None",
            b2 => b2.Checkbox(selected, v => SetChecked(option, v), size: ComponentSize.Small),
            size: ComponentSize.Small, labelWidth: Dimension.Auto(), onClick: () => SetChecked(option, !selected),
            // A list row is a flex row, so without this the labeled widget only grows to its content.
            style: Box().WidthFull());
    }

    private void DrawOption(Rect rect, K? option)
    {
        var selected = IsChecked(option);
        Widgets.CheckboxLabeled(rect, option != null ? _label(option) : "None", ref selected);
        SetChecked(option, selected);
    }
}
