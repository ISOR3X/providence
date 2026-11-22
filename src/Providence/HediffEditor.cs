using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     What the hediff sections (<c>HediffSection_*</c>) and the hediffs table share: how a severity is edited, how a
///     stage and a body part are picked, and the like. The widgets themselves are in the sections, drawn by
///     <see cref="HediffPanel" />.
///     <para>
///         A live hediff is edited through <see cref="DeathGuard" />: an edit that would kill is asked about. A draft is
///         not: nothing it does reaches the pawn, and the add asks once, as a whole.
///     </para>
/// </summary>
public static class HediffEditor
{
    /// <summary>The width of a button or number input in the details.</summary>
    internal const float PickerWidth = 180f;

    /// <summary>The height of three rows of widgets and the gaps between them, as a draft keeps room for.</summary>
    public static readonly float DraftMinHeight =
        3f * UIUtility.ButtonHeight + 2f * GenUI.GapTiny + 2f * GenUI.GapSmall;

    /// <summary>What the picker shows before a hediff is selected: the room a draft would take.</summary>
    public static void DrawPlaceholder(UIBranch b)
    {
        b.Div(d => d.Text("No item selected", Box().TextColor(ColoredText.SubtleGrayColor)),
            style: Row().MinHeight(DraftMinHeight).ItemsCenter().JustifyCenter());
    }

    /// <summary>
    ///     How a hediff's severity is edited, as the whole number shown, its range, and how to set it.
    ///     <see cref="Suffix" /> is the unit shown after the number: "%" for everything but a level, which is a plain
    ///     number (and has the word "Level" as its label instead).
    /// </summary>
    public readonly record struct SeverityEdit(int Value, int Min, int Max, Action<int> Set, string Suffix);

    /// <summary>
    ///     Whether the severity means anything for the hediff. An implant, an added part or a missing part just is or
    ///     is not there: the number would only be one that does nothing.
    /// </summary>
    public static bool HasSeverity(Hediff h)
    {
        return h is not (Hediff_Implant or Hediff_MissingPart);
    }

    /// <summary>
    ///     Levels (a psylink) are their own number that overwrites the severity every tick, so they are edited through
    ///     it. Everything else is shown as a percentage: a fraction of the whole, and for an injury (whose severity is
    ///     the damage taken, in hit points) the share of what its part can take, so that higher is worse as with the rest.
    /// </summary>
    public static SeverityEdit EditOf(Hediff h, bool live)
    {
        if (h is Hediff_Level level)
        {
            var levelMin = Mathf.Max(1, Mathf.CeilToInt(level.def.minSeverity));
            // A level has no limit in some defs; the input has its own then.
            var levelMax = level.def.maxSeverity > 9999f ? 9999 : Mathf.FloorToInt(level.def.maxSeverity);
            // A draft's level is not editable (see HediffSection_Severity): changing one grants what the level gives.
            return new SeverityEdit(level.level, levelMin, Mathf.Max(levelMin, levelMax),
                live ? v => SetLevel(level, v) : _ => { }, "");
        }

        var max = h.def.maxSeverity;
        if (h is Hediff_Injury && h.Part != null) max = Mathf.Min(max, h.Part.def.GetMaxHealth(h.pawn));
        // No limit in the def: the point of death if there is one, or a whole.
        if (max > 100000f) max = h.def.lethalSeverity > 0f ? h.def.lethalSeverity : 1f;
        // An injury's 100% is what its part can take; for the rest it is a whole (1.0), as vanilla's own severities go.
        var scale = h is Hediff_Injury ? 100f / Mathf.Max(max, 1f) : 100f;
        return new SeverityEdit(Mathf.RoundToInt(h.Severity * scale), 1, Mathf.Max(1, Mathf.RoundToInt(max * scale)),
            v => SetSeverity(h, live, v / scale, $"Setting {h.LabelCap} to {v}%"), "%");
    }

    /// <summary>Runs an edit: asking first if it would kill the pawn for a live hediff, straight away for a draft.</summary>
    private static void Edit(Hediff h, bool live, Func<string?> causeIfApplied, Action apply, string what)
    {
        if (live) DeathGuard.Confirm(h.pawn, causeIfApplied, apply, what);
        else apply();
    }

    private static void SetSeverity(Hediff h, bool live, float severity, string what)
    {
        Edit(h, live, () => DeathGuard.CauseIfSeverity(h, severity), () => h.Severity = severity, what);
    }

    /// <summary>
    ///     Vanilla's own way to change a level. A psylink is told not to send its "level gained" letter, but still
    ///     grants the psycast of each new level, as it does in the game.
    /// </summary>
    private static void SetLevel(Hediff_Level level, int target)
    {
        if (level is Hediff_Psylink psylink) psylink.ChangeLevel(target - psylink.level, false);
        else level.SetLevelTo(target);
        // The severity follows the level on the next tick, which a paused game does not have: the stage is read from it.
        level.Severity = level.level;
    }

    /// <summary>
    ///     Moves a hediff to the start of a stage. A stage is only the severity (or level) it falls in, so this is the
    ///     lowest one that is in it. What the stage does (a pregnancy's trimester message, say) happens as it would in
    ///     the game.
    /// </summary>
    private static void SetStage(Hediff h, bool live, int index)
    {
        var min = h.def.stages[index].minSeverity;
        if (h is Hediff_Level level) SetLevel(level, Mathf.Max(1, Mathf.CeilToInt(min)));
        // A severity of zero (a first stage) removes the hediff; the severity edit's own lowest is 1%.
        else SetSeverity(h, live, Mathf.Max(min, 0.01f), $"Moving {h.LabelCap} to {StageLabel(h.def, index)}");
    }

    /// <summary>
    ///     A stage's label, or "Stage N" without one. Vanilla repeats labels (blood loss has two "minor"), so a label
    ///     shared with another stage gets its number to tell them apart.
    /// </summary>
    public static string StageLabel(HediffDef def, int index)
    {
        var stages = def.stages;
        var label = stages[index].label;
        if (label.NullOrEmpty()) return $"Stage {index + 1}";
        var text = label.CapitalizeFirst();
        return stages.Count(s => s.label == label) > 1 ? $"{text} ({index + 1})" : text;
    }

    internal static void OpenStageMenu(Hediff h, bool live)
    {
        var current = h.CurStageIndex;
        Find.WindowStack.Add(new FloatMenu([
            .. h.def.stages.Select((_, i) =>
                new FloatMenuOption(StageLabel(h.def, i), i == current ? null : () => SetStage(h, live, i)))
        ]));
    }

    /// <summary>
    ///     A body part menu: only the parts the hediff can be on, and "Whole body" only if it can be on none.
    ///     <paramref name="def" /> is null before one is chosen, which lists everything.
    /// </summary>
    public static void OpenPartMenu(Pawn pawn, HediffDef? def, Action<BodyPartRecord?> pick)
    {
        List<FloatMenuOption> options = [];
        if (def == null || HediffParts.AllowsWholeBody(def))
            options.Add(new FloatMenuOption(HediffParts.NoPartLabel(def).Colorize(ColoredText.SubtleGrayColor),
                () => pick(null)));
        options.AddRange(
            HediffParts.For(pawn, def).Select(part => new FloatMenuOption(part.LabelCap, () => pick(part))));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    /// <summary>The body part row: a button that opens the menu of the parts the hediff can be on.</summary>
    public static void DrawPart(UIBranch d, Pawn pawn, HediffDef? def, BodyPartRecord? part,
        Action<BodyPartRecord?> set)
    {
        d.LabeledWidget("Body part", w => w.Button(part?.LabelCap ?? HediffParts.NoPartLabel(def),
                onClick: _ => OpenPartMenu(pawn, def, set), style: Box().Width(PickerWidth)),
            labelWidth: StandardComponentSize.LabelSpacing_Default);
    }

    /// <summary>A tooltip saying why a widget is disabled, or none without a reason.</summary>
    internal static Action<Rect>? Why(string? reason)
    {
        return reason == null ? null : r => TooltipHandler.TipRegion(r, "Disabled: " + reason);
    }
}
