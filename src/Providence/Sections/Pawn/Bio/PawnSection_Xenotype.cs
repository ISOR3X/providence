using System.Collections.Generic;
using System.Linq;
using Providence;
using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_Xenotype() : SectionWorker<Pawn>("Xenotype", SectionCategory.General)
{
    public override int Order => 50;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.BiotechActive && obj is Pawn { genes: not null } p && p.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.LabeledWidget("Xenotype", b2 => b2.Button(t.genes.XenotypeLabelCap, t.genes.XenotypeIcon,
            onClick: _ => OpenMenu(t), style: Box().Width(180f)), labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    // Mirrors the xenotype button in vanilla's starting pawn setup: every xenotype, the saved custom ones,
    // and an entry that opens the game's own xenotype editor.
    private static void OpenMenu(Pawn pawn)
    {
        var options = new List<FloatMenuOption>
        {
            new("XenotypeEditor".Translate() + "...", () => Find.WindowStack.Add(new Dialog_CreateXenotype(-1, () =>
            {
                CharacterCardUtility.cachedCustomXenotypes = null;
                // The editor saves the xenotype to disk; the newest file is the one just made.
                var created = CharacterCardUtility.CustomXenotypesForReading.LastOrDefault();
                if (created != null)
                    ApplyCustom(pawn, created);
            })))
        };

        foreach (var def in DefDatabase<XenotypeDef>.AllDefs.OrderBy(x => -x.displayPriority))
        {
            var xenotype = def;
            options.Add(new FloatMenuOption(xenotype.LabelCap, () => pawn.genes.SetXenotype(xenotype),
                xenotype.Icon, XenotypeDef.IconColor,
                mouseoverGuiAction: r => TooltipHandler.TipRegion(r, xenotype.descriptionShort ?? xenotype.description),
                extraPartWidth: 24f, extraPartOnGUI: r => Widgets.InfoCardButton(r.x, r.y + 3f, xenotype),
                extraPartRightJustified: true));
        }

        foreach (var custom in CharacterCardUtility.CustomXenotypesForReading)
        {
            var inner = custom;
            options.Add(new FloatMenuOption($"{inner.name.CapitalizeFirst()} ({"Custom".Translate()})",
                () => ApplyCustom(pawn, inner), inner.IconDef.Icon, XenotypeDef.IconColor));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    // Same steps vanilla's PawnGenerator takes for a forced custom xenotype.
    private static void ApplyCustom(Pawn pawn, CustomXenotype custom)
    {
        pawn.genes.SetXenotype(XenotypeDefOf.Baseliner);
        pawn.genes.xenotypeName = custom.name;
        pawn.genes.iconDef = custom.IconDef;
        foreach (var gene in custom.genes)
            pawn.genes.AddGene(gene, !custom.inheritable);
    }
}
