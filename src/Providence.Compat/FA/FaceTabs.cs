using FacialAnimation;
using Providence.Components;
using UnityEngine;
using Verse;
using Void;
using Void.Components;

namespace Providence.Compat.FA;

/// <summary>
///     One part of the face Facial Animation draws on a pawn, as a tab of the styling section: a grid of the types that
///     part can have, each tile the pawn's face with that type in place of its own. The face is put together from the
///     mod's own textures and shaders, layer by layer.
/// </summary>
internal abstract class FaceTab(FacePart part, int order) : AppearanceTab<FaceTypeDef>(part.Label, order)
{
    public override TabPreview Preview => TabPreview.Face;

    public override bool On(Pawn pawn)
    {
        return pawn.story != null && part.On(pawn) && FaceSettings.UnavailableReason(pawn) == null;
    }

    public override void Prepare(Pawn pawn)
    {
        // The comps of every part are read for each tile, and cannot be asked for a color before this.
        foreach (var each in FaceParts.All) each.Initialize(pawn);
    }

    protected override IEnumerable<FaceTypeDef> Options(Pawn pawn)
    {
        return part.Options(pawn);
    }

    protected override FaceTypeDef? Current(Pawn pawn)
    {
        return part.Current(pawn);
    }

    protected override void Set(Pawn pawn, FaceTypeDef option)
    {
        part.Set(pawn, option);
    }

    protected override string Tooltip(FaceTypeDef option)
    {
        return option.label.NullOrEmpty() ? option.ReadableDefName() : option.LabelCap.ToString();
    }

    /// <summary>The pawn's face with this type in place of its own, so a part is seen where it goes.</summary>
    protected override void DrawTile(Rect tile, Pawn pawn, FaceTypeDef option)
    {
        // Texture coordinates run from the bottom up.
        var crop = part.Crop;
        var coords = new Rect(crop.x, 1f - crop.yMax, crop.width, crop.height);
        var area = tile.ContractedBy(4f);

        foreach (var layer in FaceParts.Layers)
        {
            var shown = layer == part ? option : layer.Current(pawn);
            if (shown == null || !FaceTextures.Has(shown, pawn.gender)) continue;
            if (layer == FaceParts.Eyes && pawn.GetComp<EyeballControllerComp>() is { } eyes)
            {
                // Each eye has its own color, and the crops are centered, so each is in its own half.
                var half = new Vector2(coords.width / 2f, coords.height);
                FaceTextures.Draw(area.LeftHalf(), pawn, shown, new Rect(coords.position, half), EyeColors.Left(eyes));
                FaceTextures.Draw(area.RightHalf(), pawn, shown,
                    new Rect(new Vector2(coords.center.x, coords.y), half), EyeColors.Right(eyes));
            }
            else
            {
                FaceTextures.Draw(area, pawn, shown, coords, layer.ColorOn(pawn));
            }
        }
    }
}

internal sealed class FaceBaseTab() : FaceTab(FaceParts.Head, 100);

internal sealed class FaceBrowsTab() : FaceTab(FaceParts.Brows, 110);

internal sealed class FaceLidsTab() : FaceTab(FaceParts.Lids, 120);

internal sealed class FaceEyesTab() : FaceTab(FaceParts.Eyes, 130);

internal sealed class FaceMouthTab() : FaceTab(FaceParts.Mouth, 140);

internal sealed class FaceSkinTab() : FaceTab(FaceParts.Skin, 150);

internal static class FaceSettings
{
    /// <summary>Why the mod draws no face on this pawn, if it does not: its settings turn it off by gender, race and xenotype.</summary>
    public static string? UnavailableReason(Pawn pawn)
    {
        var settings = FacialAnimationMod.Settings;
        var genderEnabled = pawn.gender switch
        {
            Gender.Female => settings.EnableFemaleDrawing,
            Gender.Male => settings.EnableMaleDrawing,
            _ => settings.EnableNeitherDrawing
        };
        if (!genderEnabled) return "Facial Animation is turned off for this gender in its mod settings.";
        if (!settings.ShouldDrawRaceXenoType(pawn))
            return "Facial Animation is turned off for this race or xenotype in its mod settings.";
        return null;
    }
}

internal static class FaceTextures
{
    private static readonly Dictionary<(FaceTypeDef, Gender), bool> Found = [];

    /// <summary>Whether the type has a texture seen from the front, at rest.</summary>
    public static bool Has(FaceTypeDef type, Gender gender)
    {
        if (Found.TryGetValue((type, gender), out var found)) return found;

        var path = string.Format(GraphicHelper.GetTexPathPrefix(type, gender), "normal") + "_south";
        return Found[(type, gender)] = ContentFinder<Texture2D>.Get(path, false) != null;
    }

    /// <summary>
    ///     Draws the part of a type's texture, made by the shader the mod draws it with (and its mask), so it takes its
    ///     color as it does on the pawn.
    /// </summary>
    public static void Draw(Rect r, Pawn pawn, FaceTypeDef type, Rect coords, Color color)
    {
        if (MaterialOf(pawn, type, color) is not { } material) return;
        using (new GUIColor(Color.white))
        {
            GUI.DrawTextureWithTexCoords(r, BakedMaterials.Of(material), coords);
        }
    }

    /// <summary>The material the mod draws a type with, seen from the front at rest, in this color.</summary>
    private static Material? MaterialOf(Pawn pawn, FaceTypeDef type, Color color)
    {
        var shader = ShaderDatabase.LoadShader(GraphicHelper.GetSkinShader(pawn, type));
        if (shader == null) return null;
        var path = string.Format(GraphicHelper.GetTexPathPrefix(type, pawn.gender), "normal");
        var mask = GraphicHelper.GetMaskPathPrefix(type, pawn.gender);
        mask = mask == null ? null : string.Format(mask, "normal");
        return GraphicDatabase.Get<Graphic_Multi>(path, shader, Vector2.one, color, color, null, mask).MatSouth;
    }
}
