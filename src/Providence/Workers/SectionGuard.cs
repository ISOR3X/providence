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
///         is replaced by a notice. Either is logged once, with the mod it came from, however many frames it keeps
///         failing.
///     </para>
/// </summary>
internal static class SectionGuard
{
    private static readonly Style NoticeStyle = Box().TextColor(ColorLibrary.RedReadable);

    public static bool Show(SectionWorker w, object target)
    {
        try
        {
            return w.ShowFor(target);
        }
        catch (Exception e)
        {
            Report(w, "ShowFor", e);
            return false;
        }
    }

    /// <summary>Draws the section's contents, or a notice in their place if it fails.</summary>
    public static void Draw(SectionWorker w, UIBranch b, object target, IEditorContext ctx)
    {
        try
        {
            w.DrawSectionContents(b, target, ctx);
        }
        catch (Exception e)
        {
            Report(w, "drawing", e);
            Notice(b, w, "failed; see the log");
        }
    }

    private static void Notice(UIBranch b, SectionWorker w, string what)
    {
        b.Text($"{w.Label} ({ModOrigin.Of(w.GetType())}) {what}", NoticeStyle);
    }

    private static void Report(SectionWorker w, string where, Exception e)
    {
        // Once per section and place however often it fails: a draw error comes every frame.
        Log.ErrorOnce($"[Providence] Section {w.GetType().FullName} (from {ModOrigin.Of(w.GetType())}) threw in " +
                      $"{where}:\n{e}",
            w.GetType().GetHashCode() ^ where.GetHashCode());
    }
}
