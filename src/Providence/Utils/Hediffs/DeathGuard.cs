using UnityEngine;
using Verse;

namespace Providence;

/// <summary>
///     Asks before an edit that would kill a pawn. A hediff change notifies the pawn's health at once, which kills it
///     there and then, so the edit cannot just be tried and taken back: instead the pawn is put in the state the edit
///     would give it, asked whether it should be dead (vanilla's own <see cref="Pawn_HealthTracker.ShouldBeDead" />),
///     and put back, all without telling the health tracker anything happened.
///     <para>
///         It only sees what kills at once. Dying later (bleeding out, a disease worsening) is not predicted.
///     </para>
/// </summary>
public static class DeathGuard
{
    private static Dialog_MessageBox? _dialog;

    /// <summary>
    ///     Why the pawn should be dead in its present state (the same checks as <see cref="Pawn_HealthTracker.ShouldBeDead" />
    ///     ,
    ///     to name the one that fails), or null when it should not be. Worded as a clause that stands alone, for
    ///     "{edit} would kill {pawn} ({cause})": "consciousness drops too low", "the torso is destroyed".
    /// </summary>
    public static string? Cause(Pawn pawn)
    {
        var health = pawn.health;
        if (!health.ShouldBeDead()) return null;

        foreach (var h in health.hediffSet.hediffs)
            if (h.CauseDeathNow())
                return $"{h.Label} reaches a lethal level";
        if (health.ShouldBeDeadFromRequiredCapacity() is { } capacity) return $"{capacity.label} drops too low";
        if (PawnCapacityUtility.CalculatePartEfficiency(health.hediffSet, pawn.RaceProps.body.corePart) <= 0.0001f)
            return $"the {pawn.RaceProps.body.corePart.Label} is destroyed";
        return health.ShouldBeDeadFromLethalDamageThreshold()
            ? "the total damage is too high"
            : "its condition is fatal";
    }

    /// <summary>
    ///     Asks first when the edit would kill. <paramref name="causeIfApplied" /> says why it would, or null if it
    ///     would not; <paramref name="what" /> is the edit in words, for the question. While a question is open, further
    ///     edits are dropped: a slider asks for a new value every frame it is dragged.
    ///     A pawn that is dead or would die anyway is not asked about: there is nothing to prevent.
    /// </summary>
    public static void Confirm(Pawn pawn, Func<string?> causeIfApplied, Action apply, string what)
    {
        if (_dialog != null && Find.WindowStack.IsOpen(_dialog)) return;
        if (pawn.Dead || Cause(pawn) != null)
        {
            apply();
            return;
        }

        var cause = causeIfApplied();
        if (cause == null)
        {
            apply();
            return;
        }

        _dialog = Dialog_MessageBox.CreateConfirmation(
            $"{what} would kill {pawn.LabelShortCap} ({cause}). Apply it anyway?", apply, true, "Would kill");
        Find.WindowStack.Add(_dialog);
    }

    /// <summary>Why the pawn would die if <paramref name="h" /> had this severity, or null if it would not.</summary>
    public static string? CauseIfSeverity(Hediff h, float severity)
    {
        var old = h.severityInt;
        // As the severity setter keeps it, but without its notification.
        return CauseIf(h.pawn, () => h.severityInt = Mathf.Clamp(severity, h.def.minSeverity, h.def.maxSeverity),
            () => h.severityInt = old);
    }

    /// <summary>Why the pawn would die if <paramref name="h" /> were on this body part, or null if it would not.</summary>
    public static string? CauseIfPart(Hediff h, BodyPartRecord? part)
    {
        var old = h.Part;
        return CauseIf(h.pawn, () => h.Part = part, () => h.Part = old);
    }

    /// <summary>
    ///     Why the pawn would die if <paramref name="h" /> were added, or null if it would not. Vanilla's own try-out,
    ///     which also adds the parts an injury would destroy.
    /// </summary>
    public static string? CauseIfAdded(Pawn pawn, Hediff h)
    {
        string? cause = null;
        pawn.health.CheckPredicateAfterAddingHediff(h, () => (cause = Cause(pawn)) != null);
        return cause;
    }

    /// <summary>
    ///     Why the pawn would die after <paramref name="change" />, or null if it would not. The change must not tell
    ///     the health tracker anything; <paramref name="undo" /> takes it back.
    /// </summary>
    public static string? CauseIf(Pawn pawn, Action change, Action undo)
    {
        change();
        pawn.health.hediffSet.DirtyCache();
        try
        {
            return Cause(pawn);
        }
        finally
        {
            undo();
            pawn.health.hediffSet.DirtyCache();
        }
    }
}