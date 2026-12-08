namespace Providence.Compat.VEF.AnimalGenes;

/// <summary>
///     The animal genes of a living animal. A pawn has a General tab of its own, which the thing tab that
///     <see cref="ThingSection_Genes" /> attaches to does not draw for pawns, so this is the same section in that one.
/// </summary>
[RequiresMod("OskarPotocki.VanillaFactionsExpanded.Core")]
public class PawnSection_AnimalGenes : ThingSection_Genes
{
    protected override Slot AttachTo => TabWorker.Of<PawnTab_General>().Bottom;
}
