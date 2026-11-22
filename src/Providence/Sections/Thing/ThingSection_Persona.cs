using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>The name and the persona traits of a bladelink weapon.</summary>
public class ThingSection_Persona() : ThingSection("Persona weapon")
{
    public override int Order => 80;

    protected override bool Applies(Thing thing)
    {
        return thing.HasComp<CompBladelinkWeapon>() || thing.HasComp<CompGeneratedNames>();
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var names = t.TryGetComp<CompGeneratedNames>();
        var link = t.TryGetComp<CompBladelinkWeapon>();

        b.Div(b2 =>
        {
            if (names != null)
                b2.LabeledWidget("Name", row =>
                {
                    row.Input(names.name ?? "", v => names.name = v, style: Box().Width(180f));
                    row.Button(icon: ProvidenceTex.Randomize, variant: ComponentVariant.Soft,
                        size: ComponentSize.Small, onHover: r => TooltipHandler.TipRegion(r, "Random name"),
                        onClick: _ => names.Initialize(names.Props), id: "random");
                });

            if (link == null) return;
            b2.Div(chips =>
            {
                if (link.TraitsListForReading.Count == 0)
                    chips.Text("No traits", Box().TextColor(ColoredText.SubtleGrayColor));
                foreach (var trait in link.TraitsListForReading.ToList())
                    chips.Chip(trait.LabelCap, onClose: _ => link.TraitsListForReading.Remove(trait));
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap());
            b2.Button("Add trait", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenMenu(link, t), style: Box().SelfStart());
        }, style: Column(GenUI.GapSmall));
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
