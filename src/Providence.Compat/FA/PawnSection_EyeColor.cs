using FacialAnimation;
using Providence.Components;
using Verse;
using Void;
using Void.Components;

namespace Providence.Compat.FA;

/// <summary>
///     The color of a pawn's eyes, as Facial Animation has them (each eye its own), next to the other color pickers of
///     the appearance tab.
/// </summary>
[RequiresMod("Nals.FacialAnimation")]
public class PawnSection_EyeColor() : SlottedSectionWorker<Pawn>("Eye color")
{
    protected override Slot AttachTo => PawnTab_Appearance.Colors;

    public override int Order => 10;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null } pawn && FaceParts.Eyes.On(pawn) &&
               FaceSettings.UnavailableReason(pawn) == null;
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        FaceParts.Eyes.Initialize(pawn);
        if (pawn.GetComp<EyeballControllerComp>() is not { } eyes) return;
        b.LabeledColorPicker("Eye color", EyeColors.Left(eyes), _ => EyeColors.OpenMenu(pawn, eyes, ctx),
            EyeColors.Right(eyes));
    }
}
