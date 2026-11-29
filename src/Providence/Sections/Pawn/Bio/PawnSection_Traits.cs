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
using static Void.Components.ComponentTable;
using static Void.Styles;

/// <summary>
///     The pawn's traits as chips (hover for the description, the cross takes the trait away), an Add button that
///     opens a table of every trait, and under them what the pawn is incapable of.
/// </summary>
public class PawnSection_Traits() : SectionWorker<Pawn>("Traits", SectionCategory.General)
{
    public override int Order => 80;


    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story.traits: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            b2.Div(b3 =>
                {
                    // b3.Text("Traits");
                    DrawTraits(b3, t);
                    // b3.Text("Incapable of");
                    DrawIncapableOf(b3, t);
                },
                style: Grid().GapX(GenUI.GapTiny).GridCols(TrackSizingFunction.Fr(3), TrackSizingFunction.Fr(2))
                    .GridFlow(TaffyGridAutoFlow.Column));

            b2.Button("Add trait...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenTable(t, ctx), style: Box().SelfStart());
        }, style: Column(GenUI.GapTiny).HeightFull());
    }

    private static void DrawTraits(UIBranch b, Pawn pawn)
    {
        b.Div(chips =>
            {
                var traits = pawn.story.traits.TraitsSorted;
                if (traits.Count == 0)
                {
                    var empty = pawn.DevelopmentalStage.Baby()
                        ? "TraitsDevelopLaterBaby".Translate()
                        : "None".Translate();
                    chips.Text(empty, Box().TextColor(ColoredText.SubtleGrayColor));
                }

                foreach (var trait in traits)
                    chips.Chip(trait.LabelCap, onClose: _ => pawn.story.traits.RemoveTrait(trait),
                            style: Box().TextColor(TraitColor(trait)))
                        .Tooltip(() => trait.TipString(pawn));
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap().AlignContent(TaffyAlignContent.FlexStart),
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); });
    }

    private static Color TraitColor(Trait trait)
    {
        if (trait.Suppressed) return ColoredText.SubtleGrayColor;
        return trait.sourceGene != null ? ColoredText.GeneColor : Color.white;
    }

    private static void DrawIncapableOf(UIBranch b, Pawn pawn)
    {
        var tags = CharacterCardUtility.WorkTagsFrom(pawn.CombinedDisabledWorkTags).ToList();

        b.Div(b2 =>
            {
                if (tags.Count == 0)
                {
                    b2.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
                    return;
                }

                foreach (var tag in tags)
                    b2.Chip(tag.LabelTranslated().CapitalizeFirst(),
                            style: Box().TextColor(CharacterCardUtility.GetDisabledWorkTagLabelColor(pawn, tag)))
                        .Tooltip(() => CharacterCardUtility.GetWorkTypeDisabledCausedBy(pawn, tag) + "\n" +
                                       CharacterCardUtility.GetWorkTypesDisabledByWorkTag(tag));
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap().AlignContent(TaffyAlignContent.FlexStart),
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); });
    }

    private static void OpenTable(Pawn pawn, IEditorContext ctx)
    {
        var fit = new TraitFit(pawn);

        Find.WindowStack.Add(new Window_Table<TraitRecord>(
            [.. DefDatabase<TraitDef>.AllDefs.SelectMany(d => d.degreeDatas.Select(g => new TraitRecord(d, g)))],
            [

                // Coloured when it does not fit; the reasons are in the row's tooltip and the details.
                TableColumn<TraitRecord>.Text("Trait",
                    r =>
                    {
                        var c = FitReasons.LabelColor(fit, r);
                        var label = r.Degree.LabelCap;
                        // if (c != Color.white)
                        // label = "● ".Colorize(c) + label;
                        return label.Colorize(c);
                    },
                    comparison: StringComparison.CurrentCultureIgnoreCase, sortable: true,
                    sortText: r => r.Degree.LabelCap),
                TableColumns.Source<TraitRecord>(r => r.Def)
            ],
            ctx.Window,
            "Add trait",
            [
                new RowFilter_ContentSource<TraitRecord>(r => r.Def.modContentPack),
                new RowFilter_Property<TraitRecord>("Disables work",
                    r => CharacterCardUtility.WorkTagsFrom(r.Def.disabledWorkTags)
                        .Select(t => t.LabelTranslated().CapitalizeFirst())),
                new RowFilter_Property<TraitRecord>("Skill gains",
                    r => r.Degree.skillGains.Select(g => g.skill.LabelCap.ToString())),
                new RowFilter_Toggle<TraitRecord>("Compatible", fit.Compatible,
                    "Only traits that can be added and will work: the pawn has no degree of it yet, and no gene " +
                    "suppresses it.", true),
                new RowFilter_Toggle<TraitRecord>("Within limits", fit.WithinLimits,
                    "The rules the game keeps to when it gives out traits: no conflicting trait or passion, allowed " +
                    "by the backstories, and the work it needs is not disabled. Leave off to ignore them.")
            ],
            searchText: r => r.Degree.LabelCap,
            detailsSlot: (b, _, selected) => DrawDetails(b, fit, selected),
            rowTooltip: r => FitReasons.Tooltip(fit, r, r.ToTrait().TipString(pawn)),
            onApply: r =>
            {
                if (!TraitFit.TryAdd(pawn, r))
                    Messages.Message($"{pawn.LabelShortCap} already has this trait, or another degree of it.",
                        MessageTypeDefOf.RejectInput, false);
            },
            isOwned: r => TraitFit.Has(pawn, r)));
    }

    private static void DrawDetails(UIBranch b, TraitFit fit, TraitRecord? selected)
    {
        if (selected == null)
        {
            b.Text("No trait selected",
                Box().TextColor(ColoredText.SubtleGrayColor).Anchor(TextAnchor.MiddleCenter).WidthFull().HeightFull());
            return;
        }

        FitReasons.Draw(b, fit, selected);
    }
}