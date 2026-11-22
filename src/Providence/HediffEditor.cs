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

namespace Providence;

/// <summary>
///     The widgets that edit a hediff, for one that is on a pawn (the hediffs section) and for one that is only made
///     and not added yet (the add picker), so both draw the same.
///     <para>
///         A live hediff is edited through <see cref="DeathGuard" />: an edit that would kill is asked about. A draft is
///         not: nothing it does reaches the pawn, and the add asks once, as a whole.
///     </para>
///     <para>
///         A widget that does not apply to the hediff in front of it is shown disabled with a tooltip saying why; one
///         that does not apply to the mode (the part only on a draft, the age only on a live hediff) or that most hediffs
///         lack (a comp's) is left out.
///     </para>
/// </summary>
public static class HediffEditor
{
    private const float PickerWidth = 180f;

    /// <summary>The height of three rows of widgets and the gaps between them, as a draft keeps room for.</summary>
    public static readonly float DraftMinHeight =
        3f * UIUtility.ButtonHeight + 2f * GenUI.GapTiny + 2f * GenUI.GapSmall;

    // The grid of widgets. A draft sits in the picker: no background, and room for about three rows so the picker
    // does not jump as the rows change from one hediff to the next. Declared after the height they use.
    private static readonly Style LiveStyle = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.AutoFit(300f)).Padding(GenUI.GapSmall);

    private static readonly Style DraftStyle = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(300f))
        .MinHeight(DraftMinHeight).AlignContent(TaffyAlignContent.Start);

    private static readonly Style PlaceholderStyle = Box().Padding(GenUI.GapSmall).MinHeight(DraftMinHeight);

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
            // A draft's level is not editable (see Draw): changing one grants what the level gives.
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

    private static void OpenStageMenu(Hediff h, bool live)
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

    /// <summary>
    ///     Draws the widgets for <paramref name="h" />. <paramref name="live" /> is whether it is on its pawn: a
    ///     hediff that is only made (a draft) is edited without the death question, and has its part chosen here
    ///     instead of an age (the game resets the age when it is added).
    /// </summary>
    public static void Draw(UIBranch b, Hediff h, bool live)
    {
        b.Div(d =>
            {
                DrawStage(d, h, live);
                DrawSeverity(d, h, live);
                DrawImmunity(d, h, live);

                if (live)
                    d.LabeledWidget("Age (days)", w => w.InputNumber(h.ageTicks / GenDate.TicksPerDay,
                        v => h.ageTicks = v * GenDate.TicksPerDay, style: Box().Width(PickerWidth)));
                else
                    DrawPart(d, h.pawn, h.def, h.Part, p => h.Part = p);

                DrawTend(d, h, live);

                if (h.TryGetComp<HediffComp_GetsPermanent>() is { } permanent)
                    d.LabeledCheckbox("Permanent", permanent.IsPermanent, v => permanent.IsPermanent = v);

                if (live && h.Bleeding)
                    d.LabeledWidget("Bleeding", b2 => { b2.Text($"{h.BleedRateScaled.ToStringPercent()} per day"); },
                        onHover: r => TooltipHandler.TipRegion(r, 
                            "Calculated from severity, body part and race, and stops once the injury is tended, permanent or old. Can't be edited directly."));
            },
            style: live ? LiveStyle : DraftStyle.Padding(GenUI.GapTiny),
            draw: live ? r => { ProfilerGui.Fill(r, ProfilerGui.ChipBackground with { a = 0.4f }); } : null);
    }

    private static Action<Rect>? Why(string? reason)
    {
        return reason == null ? null : r => TooltipHandler.TipRegion(r, "Disabled: " + reason);
    }

    private static void DrawStage(UIBranch d, Hediff h, bool live)
    {
        // One stage has nothing to change.
        if (h.def.stages is not { Count: > 1 }) return;

        // A level's stages are its levels, which the slider below sets.
        var disabled = h is Hediff_Level;
        d.LabeledWidget("Stage", w => w.Button(StageLabel(h.def, h.CurStageIndex),
                onClick: _ => OpenStageMenu(h, live), disabled: disabled, style: Box().Width(PickerWidth)),
            labelWidth: StandardComponentSize.LabelSpacing_Default, disabled: disabled,
            onHover: Why(disabled ? "A level's stages are its levels: set it with the level slider." : null));
    }

    private static void DrawSeverity(UIBranch d, Hediff h, bool live)
    {
        var edit = EditOf(h, live);
        var reason = !HasSeverity(h) ? "An implant, added part or missing part has no severity."
            : !live && h is Hediff_Level ? "A level can be set once the hediff is added."
            : null;
        d.LabeledSlider(SeverityLabel(h), Mathf.Clamp(edit.Value, edit.Min, edit.Max),
            edit.Set, edit.Min, edit.Max, formatValue: v => v + edit.Suffix, disabled: reason != null,
            onHover: Why(reason));
    }

    /// <summary>"Level" for a level, "Tolerance" for a drug tolerance (its severity is the tolerance), else "Severity".</summary>
    private static string SeverityLabel(Hediff h)
    {
        if (h is Hediff_Level) return "Level";
        return h.def.CompProps<HediffCompProperties_DrugEffectFactor>() != null ? "Tolerance" : "Severity";
    }

    /// <summary>
    ///     The immunity to a disease, which the pawn holds per disease and not the hediff. The slider is the natural
    ///     immunity, the one that grows while sick; something that makes the pawn immune (a drug, an implant, a gene)
    ///     is shown under it, as it works whatever the slider says. A draft has no immunity yet.
    /// </summary>
    private static void DrawImmunity(UIBranch d, Hediff h, bool live)
    {
        if (h.TryGetComp<HediffComp_Immunizable>() == null) return;

        var handler = h.pawn.health.immunity;
        var record = handler.ImmunityListForReading.FirstOrDefault(r => r.hediffDef == h.def);
        d.LabeledSlider("Immunity", Mathf.RoundToInt((live ? record?.immunity ?? 0f : 0f) * 100f), v =>
            {
                if (record == null)
                {
                    record = new ImmunityRecord { hediffDef = h.def, source = h.def };
                    handler.ImmunityListForReading.Add(record);
                }

                record.immunity = v / 100f;
            }, 0, 100, formatValue: v => $"{v}%", disabled: !live,
            onHover: Why(live ? null : "immunity can be set once the hediff is added."));

        if (!live) return;

        var cause = handler.AnyHediffMakesFullyImmuneTo(h.def, out var source) ? source.LabelCap
            : handler.AnyGeneMakesFullyImmuneTo(h.def) ? "A gene" : null;
        if (cause == null) return;

        d.LabeledWidget("Immune via", b2 => b2.Text(cause), onHover: r => TooltipHandler.TipRegion(r,
            $"{cause} makes {h.pawn.LabelShortCap} immune to {h.def.label} (at least 65%), whatever the slider says."));
    }

    private static void DrawTend(UIBranch d, Hediff h, bool live)
    {
        if (h.TryGetComp<HediffComp_TendDuration>() is not { } tend) return;

        d.LabeledCheckbox("Tended", tend.IsTended, v => SetTended(h, tend, v, live));

        var untended = !tend.IsTended;
        d.LabeledSlider("Tend quality", Mathf.RoundToInt(untended ? 0f : tend.tendQuality * 100f),
            v => tend.tendQuality = v / 100f, 0, 100, formatValue: v => $"{v}%", disabled: untended,
            onHover: Why(untended ? $"{h.LabelCap} is not tended." : null));
    }

    private static void SetTended(Hediff h, HediffComp_TendDuration tend, bool tended, bool live)
    {
        if (!tended)
        {
            tend.tendTicksLeft = -1;
            tend.tendQuality = 0f;
        }
        else if (live) h.Tended(1f, 1f);
        else
        {
            // Not through the hediff: tending tells the pawn's health, which a hediff it does not have yet is not in.
            tend.tendTicksLeft = tend.TProps.TendIsPermanent ? 1 : tend.TProps.TendTicksFull;
            tend.tendQuality = 1f;
        }
    }
}