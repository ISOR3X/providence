using UnityEngine;
using Verse;
using Void;

namespace Providence;

/// <summary>
///     A section for a hediff, drawn on the hediff's page by <see cref="HediffLayout" />, so what edits a hediff lives
///     here and not in one big method. The body part section is the exception: <see cref="HediffPanel" /> shows it in
///     the add picker.
///     <para>
///         <see cref="Applies" /> hides a section for a hediff that most others lack (a comp's). A widget that has a
///         reason not to work for this hediff is drawn disabled with a tooltip (<see cref="Why" />) instead, so it is
///         still found.
///     </para>
/// </summary>
public abstract class HediffSection(string label) : SectionWorker<Hediff>(label, SectionCategory.General)
{
    protected virtual bool Applies(Hediff hediff)
    {
        return true;
    }

    public override bool ShowFor(object obj)
    {
        return obj is Hediff h && Applies(h);
    }

    /// <summary>Gives a disabled widget a tooltip saying why it is; nothing without a reason.</summary>
    protected static void Why(UINode widget, string? reason)
    {
        if (reason != null) widget.OnHover(Widgets.DrawHighlight).Tooltip(() => "Disabled: " + reason);
    }
}
