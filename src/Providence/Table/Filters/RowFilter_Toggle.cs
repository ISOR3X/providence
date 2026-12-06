using Providence.Components;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A checkbox that, when on, only lets through the rows that satisfy a condition; off, every row passes.
/// </summary>
/// <param name="label">What the checkbox says.</param>
/// <param name="passesWhenOn">Whether a row passes while the checkbox is on.</param>
/// <param name="tooltip">Said when hovering the checkbox, to explain what it keeps.</param>
/// <param name="initiallyOn">Whether the checkbox is on when the window opens.</param>
public sealed class RowFilter_Toggle<TRow>(string label, Func<TRow, bool> passesWhenOn, string? tooltip = null,
    bool initiallyOn = false) : RowFilter<TRow>
{
    private bool _enabled = initiallyOn;
    private readonly bool _default = initiallyOn;

    public override bool Passes(TRow row)
    {
        return !_enabled || passesWhenOn(row);
    }

    public override void DrawFilter(UIBranch b)
    {
        var row = b.FormField(label, b2 => b2.Checkbox(_enabled, Set, size: ComponentSize.Small),
            size: ComponentSize.Small, labelWidth: Dimension.Auto(), onClick: () => Set(!_enabled),
            style: Box().WidthFull());
        if (tooltip != null) row.OnHover(Widgets.DrawHighlight).Tooltip(() => tooltip);
    }

    protected override FilterChip? BuildChip()
    {
        if (_enabled == _default) return null;
        return new FilterChip(_enabled ? label : $"{label}: off", tooltip);
    }

    public override void Reset()
    {
        Set(_default);
    }

    private void Set(bool value)
    {
        if (value == _enabled) return;
        _enabled = value;
        MarkDirty();
    }
}
