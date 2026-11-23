using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using VSE;
using VSE.Expertise;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence.Compat.VSE;

/// <summary>
///     Every expertise of Vanilla Skills Expanded, laid out like the skills: a star that is lit when the pawn has the
///     expertise (click to give it or take it away) and its level as a number over a bar. Taking it away leaves the
///     pawn without it, so its level is 0 again. Presets give the pawn all of them, none, or those of the skills that
///     are high enough. Goes at the bottom of the pawn's tab, under a heading of its own.
/// </summary>
[RequiresMod("vanillaexpanded.skills")]
public class PawnSection_Expertise() : ModSectionWorker<Pawn>("Expertise")
{
    private const float RowHeight = 24f;

    // The star VSE shows for an expertise.
    private static readonly CachedTexture StarIcon = new("UI/Passion_Expertise");

    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { skills: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        var tracker = pawn.Expertise();

        b.Heading(Label);
        b.Div(b2 =>
            {
                foreach (var def in AllExpertise()) DrawExpertise(b2, tracker, def);
            }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapSmall).GridCols(TrackSizingFunction.AutoFill(280f)));
        b.Button("Presets", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => Find.WindowStack.Add(new FloatMenu(Presets(pawn, tracker))), style: Box().SelfStart());
    }

    /// <summary>Every expertise there is, those of a skill together and the skills in the order the game lists them.</summary>
    private static IEnumerable<ExpertiseDef> AllExpertise()
    {
        var skills = SkillUI.skillDefsInListOrderCached;
        return DefDatabase<ExpertiseDef>.AllDefs
            .OrderBy(d => d.skill == null ? int.MaxValue : skills.IndexOf(d.skill))
            .ThenBy(d => d.LabelCap.ToString(), StringComparer.CurrentCultureIgnoreCase);
    }

    private static void DrawExpertise(UIBranch b, ExpertiseTracker tracker, ExpertiseDef def)
    {
        var record = RecordOf(tracker, def);

        b.LabeledWidget(def.LabelCap, b2 =>
            {
                b2.Button(icon: record != null ? StarIcon.Texture : Widgets.PlaceholderIconTex,
                    variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                    onClick: _ => SetActive(tracker, def, record == null));

                var level = record?.Level ?? 0;
                b2.InputNumber(level, v => SetLevel(tracker, def, v), 0, MaxLevel,
                    draw: r => Widgets.FillableBar(r, level / (float)MaxLevel,
                        SkillUI.SkillBarFillTex, InspectPaneFiller.HealthTex, false),
                    variant: ComponentVariant.Ghost,
                    style: Box().Flex1().Height(RowHeight));
            },
            onHover: r => TooltipHandler.TipRegion(r, record != null ? record.FullDescription() : Tip(def)));
    }

    private static string Tip(ExpertiseDef def)
    {
        return $"{def.LabelCap.AsTipTitle()}\n{def.description}\n\n{def.Effects(1, "  - ")}";
    }

    /// <summary>The highest level an expertise has; <c>ExpertiseRecord.Learn</c> stops at it.</summary>
    private const int MaxLevel = 20;

    private static ExpertiseRecord? RecordOf(ExpertiseTracker tracker, ExpertiseDef def)
    {
        return tracker.AllExpertise.FirstOrDefault(r => r.def == def);
    }

    private static void SetActive(ExpertiseTracker tracker, ExpertiseDef def, bool active)
    {
        if (active)
        {
            if (RecordOf(tracker, def) == null) tracker.AddExpertise(def);
        }
        else
        {
            tracker.AllExpertise.RemoveAll(r => r.def == def);
        }

        ClearStatCaches();
    }

    /// <summary>A level above 0 for an expertise the pawn does not have gives it.</summary>
    private static void SetLevel(ExpertiseTracker tracker, ExpertiseDef def, int level)
    {
        level = Mathf.Clamp(level, 0, MaxLevel);
        var record = RecordOf(tracker, def);
        if (record == null)
        {
            if (level == 0) return;
            tracker.AddExpertise(def);
            record = RecordOf(tracker, def)!;
        }

        if (record.Level == level) return;
        record.Level = level;
        // Progress towards the next level belongs to the level it was made for.
        record.XpRequiredForLevelUp = SkillRecord.XpRequiredToLevelUpFrom(level);
        record.XpSinceLastLevel = 0f;
        ClearStatCaches();
    }

    /// <summary>The stats an expertise changes are cached, so what it gives only shows once they are cleared.</summary>
    private static void ClearStatCaches()
    {
        foreach (var stat in DefDatabase<StatDef>.AllDefsListForReading) stat.Worker.TryClearCache();
    }

    private static List<FloatMenuOption> Presets(Pawn pawn, ExpertiseTracker tracker)
    {
        void Each(Func<ExpertiseDef, bool> active)
        {
            foreach (var def in DefDatabase<ExpertiseDef>.AllDefs) SetActive(tracker, def, active(def));
        }

        return
        [
            new FloatMenuOption("All expertise", () => Each(_ => true)),
            new FloatMenuOption("No expertise", () => Each(_ => false)),
            // The level VSE asks of a skill to get an expertise in it (a setting of the mod).
            new FloatMenuOption("Where the skill is high enough", () => Each(d =>
                d.skill != null && pawn.skills.GetSkill(d.skill) is { } s &&
                s.Level >= SkillsMod.Settings.LevelToGetExpertise))
        ];
    }
}
