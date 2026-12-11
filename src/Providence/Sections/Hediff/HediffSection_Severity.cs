using UnityEngine;
using Verse;
using Void;
using Void.Components;

namespace Providence;

/// <summary>
///     The hediff's severity, or its level. Also where severity is edited for the rest: the stage section and the
///     hediffs table go through <see cref="EditOf" />, <see cref="SetSeverity" /> and <see cref="SetLevel" />.
///     <para>
///         An edit goes through <see cref="DeathGuard" />: one that would kill is asked about.
///     </para>
/// </summary>
public class HediffSection_Severity() : HediffSection("Severity")
{
    // A cheat's effects are set one by one; its severity does nothing.
    protected override bool Applies(Hediff h)
    {
        return h is not Hediff_Cheat;
    }

    protected override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var edit = EditOf(h);
        var reason = !HasSeverity(h) ? "An implant, added part or missing part has no severity." : null;
        Why(b.LabeledSlider(SeverityLabel(h), Mathf.Clamp(edit.Value, edit.Min, edit.Max),
                edit.Set, edit.Min, edit.Max, formatValue: v => v + edit.Suffix, disabled: reason != null),
            reason);
    }

    /// <summary>"Level" for a level, "Tolerance" for a drug tolerance (its severity is the tolerance), else "Severity".</summary>
    private static string SeverityLabel(Hediff h)
    {
        if (h is Hediff_Level) return "Level";
        return h.def.CompProps<HediffCompProperties_DrugEffectFactor>() != null ? "Tolerance" : "Severity";
    }

    /// <summary>
    ///     Whether the severity means anything for the hediff. An implant, an added part or a missing part just is or
    ///     is not there: the number would only be one that does nothing.
    /// </summary>
    public static bool HasSeverity(Hediff h)
    {
        return h is not (Hediff_Implant or Hediff_MissingPart or Hediff_Cheat);
    }

    /// <summary>
    ///     Levels (a psylink) are their own number that overwrites the severity every tick, so they are edited through
    ///     it. Everything else is shown as a percentage: a fraction of the whole, and for an injury (whose severity is
    ///     the damage taken, in hit points) the share of what its part can take, so that higher is worse as with the rest.
    /// </summary>
    public static SeverityEdit EditOf(Hediff h)
    {
        if (h is Hediff_Level level)
        {
            var levelMin = Mathf.Max(1, Mathf.CeilToInt(level.def.minSeverity));
            // A level has no limit in some defs; the input has its own then.
            var levelMax = level.def.maxSeverity > 9999f ? 9999 : Mathf.FloorToInt(level.def.maxSeverity);
            return new SeverityEdit(level.level, levelMin, Mathf.Max(levelMin, levelMax), v => SetLevel(level, v), "");
        }

        var max = h.def.maxSeverity;
        if (h is Hediff_Injury && h.Part != null) max = Mathf.Min(max, h.Part.def.GetMaxHealth(h.pawn));
        // No limit in the def: the point of death if there is one, or a whole.
        if (max > 100000f) max = h.def.lethalSeverity > 0f ? h.def.lethalSeverity : 1f;
        // An injury's 100% is what its part can take; for the rest it is a whole (1.0), as vanilla's own severities go.
        var scale = h is Hediff_Injury ? 100f / Mathf.Max(max, 1f) : 100f;
        return new SeverityEdit(Mathf.RoundToInt(h.Severity * scale), 1, Mathf.Max(1, Mathf.RoundToInt(max * scale)),
            v => SetSeverity(h, v / scale, $"Setting {h.LabelCap} to {v}%"), "%");
    }

    /// <summary>Sets the severity, asking first if it would kill the pawn.</summary>
    internal static void SetSeverity(Hediff h, float severity, string what)
    {
        DeathGuard.Confirm(h.pawn, () => DeathGuard.CauseIfSeverity(h, severity), () => h.Severity = severity, what);
    }

    /// <summary>
    ///     Vanilla's own way to change a level. A psylink is told not to send its "level gained" letter, but still
    ///     grants the psycast of each new level, as it does in the game.
    /// </summary>
    internal static void SetLevel(Hediff_Level level, int target)
    {
        if (level is Hediff_Psylink psylink) psylink.ChangeLevel(target - psylink.level, false);
        else level.SetLevelTo(target);
        // The severity follows the level on the next tick, which a paused game does not have: the stage is read from it.
        level.Severity = level.level;
    }

    /// <summary>
    ///     How a hediff's severity is edited, as the whole number shown, its range, and how to set it.
    ///     <see cref="Suffix" /> is the unit shown after the number: "%" for everything but a level, which is a plain
    ///     number (and has the word "Level" as its label instead).
    /// </summary>
    public readonly record struct SeverityEdit(int Value, int Min, int Max, Action<int> Set, string Suffix);
}