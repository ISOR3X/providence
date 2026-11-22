using Providence.Components;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>The body part a hediff is on. Chosen for one that is not added yet; a live hediff stays where it is.</summary>
public class HediffSection_Part() : HediffSection("Body part")
{
    public override int Order => 40;

    public override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        b.LabeledWidget("Body part", w => w.Button(h.Part?.LabelCap ?? HediffParts.NoPartLabel(h.def),
                onClick: _ => OpenMenu(h), style: Box().Width(StandardComponentSize.ButtonWidth_Default)),
            labelWidth: StandardComponentSize.LabelSpacing_Default);
    }

    /// <summary>A menu of only the parts the hediff can be on, and "Whole body" only if it can be on none.</summary>
    private static void OpenMenu(Hediff h)
    {
        List<FloatMenuOption> options = [];
        if (HediffParts.AllowsWholeBody(h.def))
            options.Add(new FloatMenuOption(HediffParts.NoPartLabel(h.def).Colorize(ColoredText.SubtleGrayColor),
                () => h.Part = null));
        options.AddRange(HediffParts.For(h.pawn, h.def)
            .Select(part => new FloatMenuOption(part.LabelCap, () => h.Part = part)));
        Find.WindowStack.Add(new FloatMenu(options));
    }
}
