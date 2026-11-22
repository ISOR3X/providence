using Providence.Components;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence.Compat.Ancients;

/// <summary>
///     The power plants of Vanilla Quests Expanded: Ancients run for a while and then stop until someone kicks them.
///     This sets whether one is running, how long it has left, and the power it gives on top of the usual.
///     Goes at the bottom of the thing's tab, under a heading of its own.
/// </summary>
[RequiresMod("vanillaquestsexpanded.ancients")]
public class AncientsSection_KickablePower() : ModSectionWorker<Thing>("Kickable power")
{
    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Thing t && KickablePower.Instance?.Find(t) != null;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var plant = KickablePower.Instance!;
        var comp = plant.Find(t)!;

        b.Heading(Label);
        b.LabeledCheckbox("Running", plant.Active(comp), v => plant.SetActive(comp, v),
            onHover: r => TooltipHandler.TipRegion(r, "Whether it gives power. It stops by itself when the time is up."));
        b.LabeledWidget("Extra power", b2 => b2.InputNumber(plant.ExtraPower(comp), v => plant.SetExtraPower(comp, v),
                0, 10000, style: Box().Flex1()),
            labelWidth: StandardComponentSize.LabelSpacing_Large,
            onHover: r => TooltipHandler.TipRegion(r, "Power it gives on top of what it usually does, in W."));
        b.LabeledWidget("Ticks left", b2 => b2.InputNumber(plant.TicksLeft(comp), v => plant.SetTicksLeft(comp, v),
                0, 600000, style: Box().Flex1()),
            labelWidth: StandardComponentSize.LabelSpacing_Large,
            onHover: r => TooltipHandler.TipRegion(r, "Ticks until it stops and needs another kick."));
    }
}
