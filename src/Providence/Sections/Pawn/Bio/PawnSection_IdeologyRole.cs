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
