using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>The name and the persona traits of a bladelink weapon.</summary>
public class ThingSection_PersonaTraits() : ThingSection("Persona weapon traits")
{
    public override int Order => 80;

    protected override bool Applies(Thing thing)
    {
        return thing.HasComp<CompBladelinkWeapon>() || thing.HasComp<CompGeneratedNames>();
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var link = t.TryGetComp<CompBladelinkWeapon>();

        b.Div(b2 =>
        {
            if (link == null) return;
            b2.Div(chips =>
            {
                if (link.TraitsListForReading.Count == 0)
                    chips.Text("No traits", Box().TextColor(ColoredText.SubtleGrayColor));
                foreach (var trait in link.TraitsListForReading.ToList())
                    chips.Chip(trait.LabelCap, onClose: _ => link.TraitsListForReading.Remove(trait),
                        onHover: r => TooltipHandler.TipRegion(r, trait.description));
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap().AlignContent(TaffyAlignContent.FlexStart),
                draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); });
            b2.Button("Add trait...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenMenu(link, t), style: Box().SelfStart());
        }, style: Column(GenUI.GapTiny));
    }

    private static void OpenMenu(CompBladelinkWeapon link, Thing thing)
    {
        // The ones that fit this weapon first; the others are shown dimmed and say why when clicked.
        Find.WindowStack.Add(new FloatMenu(DefDatabase<WeaponTraitDef>.AllDefs
            .OrderBy(def => !link.CanAddTrait(def)).Select(def =>
            {
                var canAdd = link.CanAddTrait(def);
                return new FloatMenuOption(def.LabelCap.Colorize(canAdd ? Color.white : ColoredText.SubtleGrayColor),
                    () =>
                    {
                        if (canAdd) link.TraitsListForReading.Add(def);
                        else
                            Messages.Message("TraitDisallowedByKind".Translate(def.label, thing.Label),
                                MessageTypeDefOf.RejectInput);
                    });
            }).ToList()));
    }
}