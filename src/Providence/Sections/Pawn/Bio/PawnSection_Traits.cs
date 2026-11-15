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
            }, style: Grid().GapX(GenUI.GapTiny).GridCols(TrackSizingFunction.Fr(3), TrackSizingFunction.Fr(2)).GridFlow(TaffyGridAutoFlow.Column));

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
                        onHover: r => TooltipHandler.TipRegion(r, trait.TipString(pawn)),
                        style: Box().TextColor(TraitColor(trait)));
            }, style: Row(GenUI.GapTiny).MinHeight(48f + GenUI.GapTiny * 3).Padding(GenUI.GapTiny).FlexWrap(),
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground); });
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
                    b2.Chip(tag.LabelTranslated().CapitalizeFirst(), onHover: r =>
                        {
                            TooltipHandler.TipRegion(r,
                                CharacterCardUtility.GetWorkTypeDisabledCausedBy(pawn, tag) + "\n" +
                                CharacterCardUtility.GetWorkTypesDisabledByWorkTag(tag));
                        },
                        style: Box().TextColor(CharacterCardUtility.GetDisabledWorkTagLabelColor(pawn, tag)));
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap().AlignContent(TaffyAlignContent.FlexStart),
            draw: r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground); });
    }

    private static void OpenTable(Pawn pawn, IEditorContext ctx)
    {
        Find.WindowStack.Add(new Window_Table<TraitRecord>(
            [.. DefDatabase<TraitDef>.AllDefs.SelectMany(d => d.degreeDatas.Select(g => new TraitRecord(d, g)))],
            [
                TableColumn<TraitRecord>.Text("Trait", r => r.Degree.LabelCap,
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<TraitRecord>.Text("Source", r => r.Def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Add trait",
            [
                new RowFilter_Property<TraitRecord>("Source", r => r.Def.modContentPack?.Name),
                new RowFilter_Property<TraitRecord>("Disables work",
                    r => CharacterCardUtility.WorkTagsFrom(r.Def.disabledWorkTags)
                        .Select(t => t.LabelTranslated().CapitalizeFirst())),
                new RowFilter_Property<TraitRecord>("Skill gains",
                    r => r.Degree.skillGains.Select(g => g.skill.LabelCap.ToString()))
            ],
            searchText: r => r.Degree.LabelCap,
            onRowHover: (rect, r) => TooltipHandler.TipRegion(rect, r.ToTrait().TipString(pawn)),
            detailsSlot: (b, _, selected) => b.Text(
                $"Selected: {selected?.Degree.LabelCap ?? "None"}", Box().SelfEnd().MarginTop(GenUI.GapSmall)),
            onApply: r =>
            {
                if (pawn.story.traits.HasTrait(r.Def, r.Degree.degree)) return;
                pawn.story.traits.GainTrait(r.ToTrait());
            }));
    }

    /// <summary>A trait def holds several degrees, each of which is a trait of its own to pick.</summary>
    private sealed record TraitRecord(TraitDef Def, TraitDegreeData Degree)
    {
        public Trait ToTrait()
        {
            return new Trait(Def, Degree.degree);
        }
    }
}