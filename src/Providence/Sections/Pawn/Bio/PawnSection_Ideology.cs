using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_Ideology() : SectionWorker<Pawn>("Ideoligion", SectionCategory.General)
{
    public override int Order => 110;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.IdeologyActive && obj is Pawn { ideo: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var ideo = t.ideo.Ideo;
        b.LabeledWidget("Ideoligion", b2 => b2.Button(ideo?.name ?? "None", ideo?.Icon ?? Widgets.PlaceholderIconTex,
            ideo?.Color ?? Color.white, onHover: r =>
            {
                if (ideo != null) TooltipHandler.TipRegion(r, Tooltip(t, ideo));
            }, onClick: _ => OpenMenu(t), style: Box().Width(180f)), labelWidth: 140f);
    }

    private static void OpenMenu(Pawn pawn)
    {
        List<FloatMenuOption> options =
        [
            .. Find.IdeoManager.IdeosInViewOrder.Select(ideo =>
                new FloatMenuOption(ideo.name, () => pawn.ideo.SetIdeo(ideo), ideo.Icon, ideo.Color)),
            new("None".Colorize(ColoredText.SubtleGrayColor), () => pawn.ideo.SetIdeo(null),
                Widgets.PlaceholderIconTex, Color.white)
        ];
        Find.WindowStack.Add(new FloatMenu(options));
    }

    // Like IdeoUIUtility.DrawIdeoPlate.
    private static string Tooltip(Pawn pawn, Ideo ideo)
    {
        var text = ideo.name.Colorize(ColoredText.TipSectionTitleColor) + "\n" +
                   "Certainty".Translate().CapitalizeFirst() + ": " + pawn.ideo.Certainty.ToStringPercent();
        if (pawn.ideo.PreviousIdeos.Any())
            text += "\n\n" + "Formerly".Translate().CapitalizeFirst() + ": \n" +
                    pawn.ideo.PreviousIdeos.Select(x => x.name).ToLineList("  - ");
        return text;
    }
}

public class PawnSection_IdeologyCertainty() : SectionWorker<Pawn>("Certainty", SectionCategory.General)
{
    public override int Order => 120;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.IdeologyActive && obj is Pawn { ideo.Ideo: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var percent = Mathf.RoundToInt(t.ideo.Certainty * 100f);
        b.LabeledWidget("Ideology certainty", b2 =>
        {
            b2.Div(b3 =>
            {
                b3.Slider(percent, v => t.ideo.certaintyInt = v / 100f, 0, 100, 5, style: Box().Flex1().Height(UIUtility.ButtonHeight));
                b3.Text(t.ideo.Certainty.ToStringPercent(), style: Box().Anchor(TextAnchor.MiddleRight).Width(40f));
            }, style: Row(GenUI.GapTiny).Width(StandardComponentSize.ButtonWidth_Default).JustifyBetween().ItemsCenter());
        }, labelWidth: 140f);
    }
}

public class PawnSection_IdeologyRole() : SectionWorker<Pawn>("Role", SectionCategory.General)
{
    public override int Order => 130;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.IdeologyActive && obj is Pawn { Ideo: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var role = t.Ideo.GetRole(t);
        b.LabeledWidget("Ideology role", b2 => b2.Button(role?.Label ?? "None", role?.Icon ?? Widgets.PlaceholderIconTex,
            role != null ? t.Ideo.Color : Color.white, onHover: r =>
            {
                if (role != null) TooltipHandler.TipRegion(r, role.GetTip());
            }, onClick: _ => OpenMenu(t, role), style: Box().Width(180f)), labelWidth: 140f);
    }

    private static void OpenMenu(Pawn pawn, Precept_Role? current)
    {
        List<FloatMenuOption> options =
        [
            .. pawn.Ideo.cachedPossibleRoles.Select(role =>
                new FloatMenuOption(role.LabelForPawn(pawn), () =>
                {
                    if (current == role) return;
                    current?.Unassign(pawn, false);
                    role.Assign(pawn, true);
                }, role.Icon, pawn.Ideo.Color)),
            new("None".Colorize(ColoredText.SubtleGrayColor), () => current?.Unassign(pawn, false),
                Widgets.PlaceholderIconTex, Color.white)
        ];
        Find.WindowStack.Add(new FloatMenu(options));
    }
}
