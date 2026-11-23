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

/// <summary>
///     One row per skill: its passion (click to cycle, shift-click to go back) and its level as a number input drawn
///     over a bar. Presets in the menu set every level or passion at once.
/// </summary>
public class PawnSection_Skills() : SectionWorker<Pawn>("Skills", SectionCategory.General)
{
    public override int Order => 90;

    private const float RowHeight = 24f;

    // The passions of vanilla, for when no mod says otherwise. Built on first use: the icons are not loaded at startup.
    private static IReadOnlyList<PassionOption>? _vanillaPassions;

    private static IReadOnlyList<PassionOption> Passions =>
        ExtensionPoint<IPassionProvider>.First?.Options ?? (_vanillaPassions ??=
        [
            new PassionOption((int)Passion.None, "none", Widgets.PlaceholderIconTex),
            new PassionOption((int)Passion.Minor, "interested", SkillUI.PassionMinorIcon),
            new PassionOption((int)Passion.Major, "burning", SkillUI.PassionMajorIcon)
        ]);

    // Not a static initialiser: the defs are not loaded yet when this class is first touched at startup.
    private static float? _labelWidth;

    private static float LabelWidth => _labelWidth ??= DefDatabase<SkillDef>.AllDefsListForReading
        .Max(s => s.skillLabel.GetWidthCached()) + GenUI.GapLabel;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { skills: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            foreach (var def in SkillUI.skillDefsInListOrderCached) DrawSkill(b2, t, def);
        }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapSmall).GridCols(TrackSizingFunction.AutoFill(240f)));
        b.Button("Presets", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => Find.WindowStack.Add(new FloatMenu(Presets(t))), style: Box().SelfStart());
    }

    private static void DrawSkill(UIBranch b, Pawn pawn, SkillDef def)
    {
        var skill = pawn.skills.GetSkill(def);

        b.LabeledWidget(def.LabelCap, b2 =>
            {
                b2.Button(icon: PassionIcon(skill.passion), variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                    onClick: _ => CyclePassion(skill, Event.current.shift ? -1 : 1));

                if (skill.TotallyDisabled)
                {
                    b2.Text("-", Box().TextColor(SkillUI.DisabledSkillColor).Height(RowHeight).Anchor(TextAnchor.MiddleLeft));
                    return;
                }

                var (min, max) = Bounds(skill);
                b2.InputNumber(skill.GetLevel(), v => SetLevel(skill, v), min, max,
                    draw: r => Widgets.FillableBar(r, skill.GetLevel() / (float)SkillRecord.MaxLevel,
                        BarTexture(skill), InspectPaneFiller.HealthTex, false),
                    variant: ComponentVariant.Ghost,
                    style: Box().Flex1().Height(RowHeight).TextColor(LevelColor(skill)));
            },
            onHover: r => TooltipHandler.TipRegion(r, SkillUI.GetSkillDescription(skill)));
    }

    private static List<FloatMenuOption> Presets(Pawn p)
    {
        var skills = SkillUI.skillDefsInListOrderCached;

        void Each(Func<SkillRecord, int>? level = null, Func<PassionOption>? passion = null)
        {
            foreach (var def in skills)
            {
                var s = p.skills.GetSkill(def);
                if (level != null) SetLevel(s, level(s));
                if (passion != null) SetPassion(s, passion().Value);
            }
        }

        return
        [
            new FloatMenuOption("Minimize levels", () => Each(s => Bounds(s).min)),
            new FloatMenuOption("Maximize levels", () => Each(s => Bounds(s).max)),
            new FloatMenuOption("Randomize levels", () => Each(s =>
            {
                var (min, max) = Bounds(s);
                return Rand.RangeInclusive(min, max);
            })),
            new FloatMenuOption("No passions", () => Each(passion: () => Passions[0])),
            new FloatMenuOption("Maximize passions", () => Each(passion: () => Passions[^1])),
            new FloatMenuOption("Randomize passions", () => Each(passion: () => Passions.RandomElement()))
        ];
    }

    /// <summary>The levels that can be shown: an aptitude shifts the level the pawn actually has.</summary>
    private static (int min, int max) Bounds(SkillRecord s)
    {
        return (Math.Max(SkillRecord.MinLevel, SkillRecord.MinLevel + s.Aptitude),
            Math.Min(SkillRecord.MaxLevel, SkillRecord.MaxLevel + s.Aptitude));
    }

    private static void SetLevel(SkillRecord skill, int level)
    {
        if (skill.TotallyDisabled || level == skill.GetLevel()) return;
        skill.Level = Mathf.Clamp(level - skill.Aptitude, SkillRecord.MinLevel, SkillRecord.MaxLevel);
    }

    private static void SetPassion(SkillRecord skill, int passion)
    {
        if (skill.TotallyDisabled) return;
        skill.passion = (Passion)passion;
    }

    /// <summary>The next (or, with a negative step, previous) passion in the list, wrapping around.</summary>
    private static void CyclePassion(SkillRecord skill, int step)
    {
        var options = Passions;
        var index = options.ToList().FindIndex(o => o.Value == (int)skill.passion);
        // A passion the list does not know (from a mod that is gone) goes to the start, or the end going back.
        var next = index < 0 ? (step > 0 ? 0 : options.Count - 1) : (index + step % options.Count + options.Count) % options.Count;
        SetPassion(skill, options[next].Value);
    }

    private static Color LevelColor(SkillRecord s)
    {
        if ((ModsConfig.BiotechActive || ModsConfig.AnomalyActive) && s.GetLevel() == 0 && s.Aptitude != 0)
            return s.Aptitude > 0 ? ColorLibrary.BrightGreen : ColorLibrary.RedReadable;
        return Color.white;
    }

    private static Texture2D BarTexture(SkillRecord s)
    {
        if (!(ModsConfig.BiotechActive || ModsConfig.AnomalyActive) || s.Aptitude == 0) return SkillUI.SkillBarFillTex;
        return s.Aptitude > 0 ? SkillUI.SkillBarAptitudePositiveTex : SkillUI.SkillBarAptitudeNegativeTex;
    }

    private static Texture2D PassionIcon(Passion p)
    {
        return Passions.FirstOrDefault(o => o.Value == (int)p)?.Icon ?? Widgets.PlaceholderIconTex;
    }
}