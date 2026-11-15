using RimWorld;
using Verse;

namespace Providence;

/// <summary>
///     Switches things on and off by the kinds of stuff they can be made from (metallic, fabric, leathery, ...). A def
///     passes if it can be made from at least one of the categories that are on; things that are not made from stuff
///     show up under "None".
/// </summary>
public sealed class RowFilter_StuffCategory()
    : RowFilter_ToggleableList<ThingDef, StuffCategoryDef>("Made from", c => c.LabelCap, [])
{
    protected override void Initialize(IReadOnlyList<ThingDef> allRows)
    {
        allOptions =
        [
            .. allRows.SelectMany(d => d.stuffCategories ?? []).Distinct().OrderBy(c => c.label)
        ];
    }

    protected override IReadOnlyList<StuffCategoryDef>? GetOptions(ThingDef row)
    {
        return row.stuffCategories is { Count: > 0 } ? row.stuffCategories : null;
    }
}
