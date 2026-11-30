using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A checkbox that, when on, only lets through apparel the pawn can put on without taking something off: it must
///     be wearable together with everything already worn (no shared layer over the same body parts).
/// </summary>
/// <param name="pawn">The pawn whose worn apparel is checked against.</param>
public sealed class RowFilter_Wearable(Func<ThingDef, bool> fits) : RowFilter<ThingDef>
{
    private bool _enabled;

    /// <summary>Against what the pawn wears.</summary>
    public RowFilter_Wearable(Pawn pawn) : this(def =>
        pawn.apparel.WornApparel.All(worn => ApparelUtility.CanWearTogether(def, worn.def, pawn.RaceProps.body)))
    {
    }

    public override bool Passes(ThingDef row)
    {
        return !_enabled || fits(row);
    }

    public override void DrawFilter(UIBranch b)
    {
        b.FormField("Won't replace", b2 => b2.Checkbox(_enabled, Set, size: ComponentSize.Small),
            size: ComponentSize.Small, labelWidth: Dimension.Auto(), onClick: () => Set(!_enabled),
            style: Box().WidthFull())
            .OnHover(Widgets.DrawHighlight).Tooltip(() => "Only apparel that can be worn together with everything already worn.");
    }

    private void Set(bool value)
    {
        if (value == _enabled) return;
        _enabled = value;
        MarkDirty();
    }
}
