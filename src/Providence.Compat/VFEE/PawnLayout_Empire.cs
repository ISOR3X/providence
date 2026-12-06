using Verse;

namespace Providence.Compat.VFEE;

/// <summary>
///     The Empire sections of a pawn, side by side in two columns, each under its heading. Goes at the bottom of the
///     pawn's General tab.
/// </summary>
[RequiresMod("OskarPotocki.VFE.Empire")]
public class PawnLayout_Empire() : SlottedLayoutWorker<Pawn>("Empire")
{
    protected override Slot AttachTo => TabWorker.Of<PawnTab_General>().Bottom;

    public override int Order => 110;

    protected override void Describe(LayoutContainer b)
    {
        b.Region(b2 =>
        {
            b2.Group<PawnSection_Honors>("Honors");
            b2.Group<PawnSection_Vassals>("Vassals");
        }, LayoutStyles.HeadingOverSection);
    }
}
