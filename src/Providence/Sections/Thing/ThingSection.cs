using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     A section for things that are not pawns (a pawn is a thing too, but has sections of its own).
/// </summary>
public abstract class ThingSection(string label) : SectionWorker<Thing>(label, SectionCategory.General)
{
    protected abstract bool Applies(Thing thing);

    public override bool ShowFor(object obj)
    {
        return obj is Thing and not Pawn && Applies((Thing)obj);
    }

    /// <summary>
    ///     Redraws a thing after its color, material or style changed, including on whoever wears or wields it.
    /// </summary>
    protected static void Refresh(Thing thing)
    {
        thing.Notify_ColorChanged();
        var wearer = thing.ParentHolder switch
        {
            Pawn_ApparelTracker a => a.pawn,
            Pawn_EquipmentTracker e => e.pawn,
            _ => null
        };
        if (wearer == null) return;
        wearer.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(wearer);
    }
}
