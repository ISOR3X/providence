using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using static Void.Components.Components;
using static Void.Styles;

public class PawnSection_Backstory() : SectionWorker<Pawn>("Backstory", SectionCategory.General)
{
    public override int Order => 70;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            DoBackstoryItem(b2, t, BackstorySlot.Childhood);
            DoBackstoryItem(b2, t, BackstorySlot.Adulthood);
        }, style: Column(GenUI.GapTiny));
    }

    private static void DoBackstoryItem(UIBranch b, Pawn pawn, BackstorySlot slot)
    {
        var backstory = pawn.story.GetBackstory(slot);
        var buttonLabel = backstory != null ? backstory.TitleCapFor(pawn.gender) : "None".Translate().ToString();

        Action<Rect>? onHover = null;
        if (backstory != null)
            onHover = r => TooltipHandler.TipRegion(r, DescribeBackstory(backstory, pawn));

        b.LabeledWidget(slot + " story", b2 => b2.Button(buttonLabel, onHover: onHover, disabled: backstory == null,
            onClick: _ => OpenTable(pawn, slot), style: Box().Width(180f)), labelWidth: 140f);
    }

    /// <summary>
    ///     The title and the description, as shown in a tooltip.
    /// </summary>
    private static string DescribeBackstory(BackstoryDef backstory, Pawn pawn)
    {
        var title = backstory.TitleCapFor(pawn.gender).Colorize(ColoredText.TipSectionTitleColor);
        return title + "\n\n" + backstory.FullDescriptionFor(pawn).Resolve();
    }

    private static void OpenTable(Pawn pawn, BackstorySlot slot)
    {
        Find.WindowStack.Add(new Window_Table<BackstoryDef>(
            [.. DefDatabase<BackstoryDef>.AllDefs.Where(def => def.slot == slot)],
            GetColumns(pawn),
            Find.WindowStack.WindowOfType<Window_Editor>(),
            $"{slot} backstory",
            GetFilters(),
            def => def.TitleCapFor(pawn.gender),
            () => slot == BackstorySlot.Adulthood ? pawn.story.Adulthood : pawn.story.Childhood,
            (b, current, selected) =>
            {
                var currentTitle = current?.TitleCapFor(pawn.gender) ?? "None";
                var newTitle = selected != null
                    ? selected.TitleCapFor(pawn.gender)
                    : "None".Colorize(ColoredText.SubtleGrayColor);

                b.Div(slotBuilder =>
                {
                    slotBuilder.Text($"Current: {currentTitle}".Colorize(ColoredText.SubtleGrayColor));
                    slotBuilder.Text($"New: {newTitle}");
                }, style: Box().Block().SelfEnd().Width(200f).MarginTop(GenUI.GapSmall));
            },
            (rect, def) => TooltipHandler.TipRegion(rect, DescribeBackstory(def, pawn)),
            onApply: def => SetBackstory(pawn, slot, def)));
    }

    private static IReadOnlyList<RowFilter<BackstoryDef>> GetFilters()
    {
        return
        [
            new RowFilter_DefContentSource<BackstoryDef>(),
            new RowFilter_SpawnCategory(),
            new RowFilter_Property<BackstoryDef>("Disables work",
                def => WorkTagLabels(def.workDisables)),
            new RowFilter_Property<BackstoryDef>("Skill gains",
                def => def.skillGains.Select(g => g.skill.LabelCap.ToString()))
        ];
    }

    private static IEnumerable<string> WorkTagLabels(WorkTags tags)
    {
        return CharacterCardUtility.WorkTagsFrom(tags).Select(t => t.LabelTranslated().CapitalizeFirst());
    }

    private static IReadOnlyList<TableColumn<BackstoryDef>> GetColumns(Pawn pawn)
    {
        return
        [
            TableColumn<BackstoryDef>.Text("Title", def => def.TitleCapFor(pawn.gender),
                comparison: StringComparison.CurrentCultureIgnoreCase),
            TableColumn<BackstoryDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor),
            TableColumn<BackstoryDef>.Text("Spawn categories", def => string.Join(", ", def.spawnCategories),
                color: ColoredText.SubtleGrayColor)
        ];
    }

    private static void SetBackstory(Pawn pawn, BackstorySlot slot, BackstoryDef backstory)
    {
        if (slot == BackstorySlot.Adulthood) pawn.story.Adulthood = backstory;
        else pawn.story.Childhood = backstory;

        // Backstories can disable work types and skills.
        pawn.Notify_DisabledWorkTypesChanged();
        pawn.skills?.Notify_SkillDisablesChanged();
    }
}