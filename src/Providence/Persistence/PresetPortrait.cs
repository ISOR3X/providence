using RimWorld;
using UnityEngine;
using Verse;
using Object = UnityEngine.Object;

namespace Providence;

/// <summary>The thumbnail saved beside a preset, and loading it back for the preset list.</summary>
public static class PresetPortrait
{
    private const int Size = 128;

    public static string PathFor(string presetPath)
    {
        return Path.ChangeExtension(presetPath, ".png");
    }

    public static void Save(Pawn pawn, string presetPath)
    {
        var source = PortraitsCache.Get(pawn, new Vector2(Size, Size), Rot4.South, renderHeadgear: true,
            renderClothes: true);
        var previous = RenderTexture.active;
        var copy = new Texture2D(source.width, source.height);
        try
        {
            RenderTexture.active = source;
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply(false, false);
            File.WriteAllBytes(PathFor(presetPath), copy.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            Object.Destroy(copy);
        }
    }

    /// <summary>The thumbnail, or null when there is none. The caller destroys the texture.</summary>
    public static Texture2D? Load(string presetPath)
    {
        var path = PathFor(presetPath);
        if (!File.Exists(path)) return null;

        var texture = new Texture2D(Size, Size, TextureFormat.ARGB32, false);
        if (texture.LoadImage(File.ReadAllBytes(path))) return texture;

        Object.Destroy(texture);
        return null;
    }
}
