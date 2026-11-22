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
