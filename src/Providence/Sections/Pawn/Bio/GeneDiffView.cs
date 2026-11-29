using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The gene picker's diff: every gene of a <see cref="GeneDraft" /> as a badge, in a section that folds away.
///     Clicking a badge selects its gene.
/// </summary>
internal sealed class GeneDiffView(GeneDraft draft)
{
    private const float BadgeSize = 40f;

    private static readonly Style GridStyle = Row(GenUI.GapTiny).FlexWrap()
        .AlignContent(TaffyAlignContent.FlexStart).MinHeight(92f).MaxHeight(140f).Padding(GenUI.GapTiny)
        .MarginBottom(GenUI.GapTiny).OverflowYScroll();

    // The badge last clicked, which tells two genes of one def apart.
    private string? _clicked;

    /// <summary>The highlighted entry: the badge last clicked, or the one that stands for the selected def.</summary>
    public GeneEntry? Highlighted(GeneDef? selected)
    {
        return selected == null
            ? null
            : draft.Entries.FirstOrDefault(e => e.Key == _clicked && e.Def == selected) ?? draft.EntryFor(selected);
    }

    /// <param name="selected">The def selected in the picker.</param>
    /// <param name="select">Selects a def in the picker.</param>
    public void Draw(UIBranch b, GeneDef? selected, Action<GeneDef> select)
    {
        var entries = draft.Entries;
        var highlighted = Highlighted(selected);

        b.Collapsible("Preview", content => content.Div(grid =>
        {
            foreach (var entry in entries) DrawBadge(grid, entry, entry == highlighted, select);
        }, draw: Widgets.DrawLightHighlight, style: GridStyle), style: Column().WidthFull());
    }

    private void DrawBadge(UIBranch b, GeneEntry entry, bool highlighted, Action<GeneDef> select)
    {
        b.Div(badge =>
            {
                var mark = Mark(entry);
                if (mark.Length > 0)
                    badge.Text(mark, Box().Absolute().InsetTop(-3f).InsetRight(3f).Font(GameFont.Small));
            }, draw: r =>
            {
                if (Tint(entry) is { } tint) Widgets.DrawBoxSolid(r, tint with { a = 0.3f });
                else Widgets.DrawHighlight(r);
                if (highlighted) Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
                Widgets.DrawHighlightIfMouseover(r);
                MouseoverSounds.DoRegion(r);
                PawnSection_Genes.DrawGeneIcon(r.ContractedBy(4f), entry.Def, entry.Xenogene,
                    entry.Change != GeneChange.Removed && (entry.Active || entry.Undecided));
            }, style: Box().Size(BadgeSize, BadgeSize).Shrink(0f), id: entry.Key)
            .OnClick(_ =>
            {
                _clicked = entry.Key;
                select(entry.Def);
            })
            .Tooltip(() => Tooltip(entry));
    }

    private static string Mark(GeneEntry entry)
    {
        return entry.Change switch
        {
            GeneChange.Added => "+",
            GeneChange.Removed => "−",
            GeneChange.Edited => "~",
            _ => ""
        };
    }

    private static Color? Tint(GeneEntry entry)
    {
        return entry.Change switch
        {
            GeneChange.Added => Colors.Success,
            GeneChange.Removed => Colors.Error,
            GeneChange.Edited => Colors.Info,
            _ => entry.Undecided || entry.NewlyOverridden ? ComponentColor.Warning.ToColor() : null
        };
    }

    private static string Tooltip(GeneEntry entry)
    {
        var type = entry.Xenogene ? "Xenogene" : "Endogene";
        var state = entry.Change switch
        {
            GeneChange.Added => $"{type}, to be added",
            GeneChange.Removed => $"{type}, to be removed",
            GeneChange.Edited => $"{type}, changed from {(entry.Xenogene ? "endogene" : "xenogene")}",
            _ => type
        };
        if (entry.Undecided)
            state += "\nThe game picks at random between this and the genes it conflicts with."
                .Colorize(ComponentColor.Warning.ToColor());
        else if (entry.OverriddenBy is { } by)
            state += $"\nOverridden by {by.LabelCap}.".Colorize(ComponentColor.Warning.ToColor());

        return $"{entry.Def.LabelCap.Colorize(ColoredText.TipSectionTitleColor)}\n{state}" +
               $"\n\n{entry.Def.DescriptionFull}";
    }
}
