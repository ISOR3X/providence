using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_EmpireTitle() : SectionWorker<Pawn>("Imperial title", SectionCategory.General)
{
    public override int Order => 140;

    public override bool ShowFor(object obj)
    {
        // Type first: without a game (main menu, mock object) there is no faction manager to ask.
        return obj is Pawn { royalty: not null } && ModsConfig.RoyaltyActive && Faction.OfEmpire != null;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var empire = Faction.OfEmpire;
        var title = t.royalty.GetCurrentTitle(empire);
        b.LabeledWidget("Empire title", b2 => b2.Button(title?.GetLabelCapFor(t) ?? "None", onHover: r =>
        {
            if (title == null) return;
            var tip = CharacterCardUtility.GetTitleTipString(t, empire, t.royalty.GetCurrentTitleInFaction(empire),
                t.royalty.GetFavor(empire));
            if (tip != null) TooltipHandler.TipRegion(r, tip);
        }, onClick: _ => OpenMenu(t, empire), style: Box().Width(180f)), labelWidth: 140f);
    }

    private static void OpenMenu(Pawn pawn, Faction empire)
    {
        List<FloatMenuOption> options =
        [
            .. empire.def.RoyalTitlesAllInSeniorityOrderForReading.Select(title =>
                new FloatMenuOption(title.GetLabelCapFor(pawn), () =>
                {
                    pawn.royalty.SetTitle(empire, title, true, false, false);
                    pawn.royalty.ResetPermitsAndPoints(empire, title);
                })),
            new("None".Colorize(ColoredText.SubtleGrayColor),
                () => pawn.royalty.SetTitle(empire, null, false, false, false))
        ];
        Find.WindowStack.Add(new FloatMenu(options));
    }
}
