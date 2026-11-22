using Verse;
using Void;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Keeps a section that throws from taking the editor with it. Sections come from other mods, and one of them
///     failing should cost the user that section, not the window.
///     <para>
///         A section that throws while deciding whether it shows is left out of the tab; one that throws while drawing
///         is replaced by a notice. Either is logged once, with the mod it came from, and after
///         <see cref="MaxFailures" /> failures in a row it is not called again until the editor is opened anew.
///     </para>
/// </summary>
internal static class SectionGuard
{
    private const int MaxFailures = 3;

    private static readonly Style NoticeStyle = Box().TextColor(ColorLibrary.RedReadable);

    /// <summary>Forgives every section, so a fixed (or hot reloaded) one is tried again.</summary>
    public static void Reset()
    {
        foreach (var w in SectionWorker.All)
        {
            w.ShowFailures = w.DrawFailures = 0;
            w.ShowDisabled = w.DrawDisabled = false;
        }
    }

    public static bool Show(SectionWorker w, object target)
    {
        if (w.ShowDisabled) return false;
        try
        {
            var show = w.ShowFor(target);
            w.ShowFailures = 0;
            return show;
        }
        catch (Exception e)
        {
            if (++w.ShowFailures >= MaxFailures) w.ShowDisabled = true;
            Report(w, "ShowFor", e, w.ShowDisabled);
            return false;
        }
    }

    /// <summary>Draws the section's contents, or a notice in their place if it fails.</summary>
    public static void Draw(SectionWorker w, UIBranch b, object target, IEditorContext ctx)
    {
        if (w.DrawDisabled)
        {
            Notice(b, w, "was turned off after it kept failing; reopen the editor to try again");
            return;
        }

        try
        {
            w.DrawSectionContents(b, target, ctx);
            w.DrawFailures = 0;
        }
        catch (Exception e)
        {
            if (++w.DrawFailures >= MaxFailures) w.DrawDisabled = true;
            Report(w, "drawing", e, w.DrawDisabled);
            Notice(b, w, "failed; see the log");
        }
    }

    private static void Notice(UIBranch b, SectionWorker w, string what)
    {
        b.Text($"{w.Label} ({ModOrigin.Of(w.GetType())}) {what}", NoticeStyle);
    }

    private static void Report(SectionWorker w, string where, Exception e, bool disabled)
    {
        // Once per section and place however often it fails: a draw error comes every frame.
        Log.ErrorOnce($"[Providence] Section {w.GetType().FullName} (from {ModOrigin.Of(w.GetType())}) threw in " +
                      $"{where}{(disabled ? " and is turned off until the editor is reopened" : "")}:\n{e}",
            w.GetType().GetHashCode() ^ where.GetHashCode() ^ (disabled ? 1 : 0));
    }
}
