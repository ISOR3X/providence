using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_Faction() : SectionWorker<Pawn>("Faction", SectionCategory.General)
{
    public override int Order => 60;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.def.CanHaveFaction;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var (label, icon, color) = Meta(t.Faction);
        b.LabeledWidget("Faction", b2 => b2.Button(label, icon, color,
            onHover: r => TooltipHandler.TipRegion(r, Tooltip(t.Faction)),
            onClick: _ => OpenMenu(t), style: Box().Width(180f)), labelWidth: 140f);
    }

    private static void OpenMenu(Pawn pawn)
    {
        List<FloatMenuOption> options = [];
        foreach (var faction in Find.FactionManager.AllFactionsInViewOrder.Prepend(null))
        {
            var f = faction;
            var (label, icon, color) = Meta(f);
            options.Add(new FloatMenuOption(label, () => pawn.SetFaction(f), icon, color,
                f == null ? MenuOptionPriority.Low : f.IsPlayer ? MenuOptionPriority.High : MenuOptionPriority.Default));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static (string label, Texture2D icon, Color color) Meta(Faction? faction)
    {
        if (faction == null) return ("Wildlife", Widgets.PlaceholderIconTex, Color.white);
        var icon = faction.def.FactionIcon;
        return (faction.def == FactionDefOf.Ancients ? faction.def.LabelCap : faction.Name,
            icon == BaseContent.BadTex ? Widgets.PlaceholderIconTex : icon, faction.Color);
    }

    private static string Tooltip(Faction? faction)
    {
        if (faction == null) return "Wildlife";
        return $"{faction.Name.Colorize(ColoredText.TipSectionTitleColor)}\n{faction.def.LabelCap}\n\n{faction.def.Description}";
    }
}
