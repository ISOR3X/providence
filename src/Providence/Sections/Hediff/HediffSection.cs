using Verse;

namespace Providence;

/// <summary>
///     A section for a hediff. Hediffs are not opened in the editor on their own: these are drawn inline by
///     <see cref="HediffPanel" /> under the pawn's hediffs and in the add picker, so what edits a hediff lives here and
///     not in one big method.
///     <para>
///         <see cref="Applies" /> hides a section for a hediff that most others lack (a comp's). A widget that has a
///         reason not to work for this hediff is drawn disabled with a tooltip instead, so it is still found.
///     </para>
/// </summary>
public abstract class HediffSection(string label) : SectionWorker<Hediff>(label, SectionCategory.Health)
{
    protected virtual bool Applies(Hediff hediff)
    {
        return true;
    }

    public override bool ShowFor(object obj)
    {
        return obj is Hediff h && Applies(h);
    }
}
