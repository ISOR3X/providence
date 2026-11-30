using FacialAnimation;
using RimWorld;
using UnityEngine;
using Verse;
using HeadTypeDef = FacialAnimation.HeadTypeDef;

namespace Providence.Compat.FA;

/// <summary>
///     One part of a pawn's face, as Facial Animation has it: a controller comp on the pawn holding one of the face type
///     defs of that part.
/// </summary>
internal abstract class FacePart(string label, Rect crop)
{
    public string Label { get; } = label;

    /// <summary>
    ///     What of the texture a tile shows, as fractions of it, from the top left. Every part is drawn on a canvas the
    ///     size of the whole head and more, on which most are a few pixels.
    /// </summary>
    public Rect Crop { get; } = crop;

    /// <summary>Whether the pawn has this part at all; the comps are added by race.</summary>
    public abstract bool On(Pawn pawn);

    public abstract FaceTypeDef? Current(Pawn pawn);

    /// <summary>The types the mod would pick from for this pawn, going by its race, gender and genes.</summary>
    public abstract IEnumerable<FaceTypeDef> Options(Pawn pawn);

    public abstract void Set(Pawn pawn, FaceTypeDef type);

    /// <summary>The color the pawn's part is drawn in.</summary>
    public abstract Color ColorOn(Pawn pawn);

    /// <summary>
    ///     Gives the pawn's comp its pawn and a face type, which the mod otherwise only does once the pawn is rendered;
    ///     before that the comp cannot be asked for its color.
    /// </summary>
    public abstract void Initialize(Pawn pawn);
}

internal sealed class FacePart<TComp, TType, TShape>(string label, Rect crop) : FacePart(label, crop)
    where TComp : ControllerBaseComp<TType, TShape>
    where TType : FaceTypeDef, new()
    where TShape : Def, IFaceShapeDef, new()
{
    public override bool On(Pawn pawn)
    {
        return pawn.GetComp<TComp>() != null;
    }

    public override FaceTypeDef? Current(Pawn pawn)
    {
        return pawn.GetComp<TComp>()?.FaceType;
    }

    public override IEnumerable<FaceTypeDef> Options(Pawn pawn)
    {
        // The mod throws drawing a type without a shader. MouthNone of Vanilla Textures Expanded is one: the only mouth
        // there without one. Its probability is 0, so no pawn gets it at random.
        return FaceTypeGenerator<TType>.GetApplicableFaceTypeDefsForRaceConsideringGenes(pawn)
            .Where(type => !type.shader.NullOrEmpty());
    }

    public override void Set(Pawn pawn, FaceTypeDef type)
    {
        var comp = pawn.GetComp<TComp>();
        if (comp == null || comp.FaceType == type) return;
        comp.FaceType = (TType)type;
        // The comp reloads its textures when the render nodes are made again.
        pawn.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(pawn);
    }

    public override Color ColorOn(Pawn pawn)
    {
        return pawn.GetComp<TComp>()?.GetCurrentColor() ?? Color.white;
    }

    public override void Initialize(Pawn pawn)
    {
        pawn.GetComp<TComp>()?.InitializeIfNeed();
    }
}

internal static class FaceParts
{
    // The crops are around where the base mod draws each part, with room for larger ones.
    public static readonly FacePart Head = new FacePart<HeadControllerComp, HeadTypeDef, HeadShapeDef>(
        "Head", Square(256f, 252f, 220f));

    public static readonly FacePart Brows = new FacePart<BrowControllerComp, BrowTypeDef, BrowShapeDef>(
        "Brows", Square(256f, 272f, 150f));

    public static readonly FacePart Lids = new FacePart<LidControllerComp, LidTypeDef, LidShapeDef>(
        "Eyelid", Square(256f, 276f, 150f));

    public static readonly FacePart Eyes = new FacePart<EyeballControllerComp, EyeballTypeDef, EyeballShapeDef>(
        "Eyes", Square(256f, 280f, 140f));

    public static readonly FacePart Mouth = new FacePart<MouthControllerComp, MouthTypeDef, MouthShapeDef>(
        "Mouth", Square(256f, 310f, 120f));

    public static readonly FacePart Skin = new FacePart<SkinControllerComp, SkinTypeDef, SkinShapeDef>(
        "Skin", Square(256f, 285f, 160f));

    /// <summary>In the order of the tabs.</summary>
    public static readonly IReadOnlyList<FacePart> All = [Head, Brows, Lids, Eyes, Mouth, Skin];

    /// <summary>In the order they are drawn over each other, as in the mod's <c>DrawFaceGraphicsComp</c>.</summary>
    public static readonly IReadOnlyList<FacePart> Layers = [Head, Eyes, Lids, Skin, Mouth, Brows];

    // The base mod's textures are 512 pixels wide and high.
    private static Rect Square(float centerX, float centerY, float size)
    {
        return new Rect((centerX - size / 2f) / 512f, (centerY - size / 2f) / 512f, size / 512f, size / 512f);
    }
}
