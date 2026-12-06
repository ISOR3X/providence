using Providence.Components;
using Verse;
using Void;
using Void.Components;
using VanillaQuestsExpandedAncients;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence.Compat.VQEA;

/// <summary>
///     The power plants of Vanilla Quests Expanded: Ancients run for a while and then stop until someone kicks them.
///     This sets whether one is running, how long it has left, and the power it gives on top of the usual.
///     Goes at the bottom of the thing's tab, under a heading of its own.
/// </summary>
[RequiresMod("vanillaquestsexpanded.ancients")]
public class AncientsSection_KickablePower() : SlottedSectionWorker<Thing>("Kickable power")
{
    protected override Slot AttachTo => TabWorker.Of<ThingTab_General>().Bottom;

    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Thing t && t.TryGetComp<CompKickablePower>() != null;
    }

    protected override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var comp = t.TryGetComp<CompKickablePower>()!;

        b.Heading(Label);
        // Starting it also flicks the switch on, as a kick does, or it would stay off.
        b.LabeledCheckbox("Running", comp.active, v =>
            {
                comp.active = v;
                if (v) comp.FlickOn();
            })
            .OnHover(Widgets.DrawHighlight).Tooltip(() => "Whether it gives power. It stops by itself when the time is up.");
        b.FormField("Extra power", b2 => b2.InputNumber(comp.extraJuice, v => comp.extraJuice = v,
                0, 10000, style: Box().Flex1()),
            labelWidth: StandardComponentSize.LabelSpacing_Large)
            .OnHover(Widgets.DrawHighlight).Tooltip(() => "Power it gives on top of what it usually does, in W.");
        b.FormField("Ticks left", b2 => b2.InputNumber(comp.countDown, v => comp.countDown = v,
                0, 600000, style: Box().Flex1()),
            labelWidth: StandardComponentSize.LabelSpacing_Large)
            .OnHover(Widgets.DrawHighlight).Tooltip(() => "Ticks until it stops and needs another kick.");
    }
}
