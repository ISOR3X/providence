using UnityEngine;
using Verse;
using Object = UnityEngine.Object;

namespace Providence.Components;

/// <summary>
///     What the game's shaders make of a material, drawn once into a texture of its own, for the tiles that show a pawn
///     with some part of its looks changed. Drawing the material straight to the screen
///     (<see cref="GenUI.DrawTextureWithMaterial" />) came out darker than the portrait, and a plain tint of the texture
///     darker still; the shader through <see cref="Graphics.Blit(Texture, RenderTexture, Material)" /> does not. The game
///     keeps one material for each graphic and color, so this stays as small as the tiles.
/// </summary>
public static class BakedMaterials
{
    // A new color is a new material, so dragging through a color picker makes a texture for every step. When what is
    // kept passes this, all of it is let go of and the tiles bake what they show again.
    private const long BudgetBytes = 96L * 1024 * 1024;

    private static readonly Dictionary<Material, RenderTexture> Cache = [];
    private static long _bytes;

    /// <summary>The material's texture as its shader draws it; transparent where the shader draws nothing.</summary>
    public static Texture Of(Material material)
    {
        if (Cache.TryGetValue(material, out var baked) && baked.IsCreated()) return baked;

        var source = material.mainTexture;
        var bytes = 4L * source.width * source.height;
        if (_bytes + bytes > BudgetBytes) Clear();
        _bytes += bytes;
        baked = new RenderTexture(source.width, source.height, 0);
        var active = RenderTexture.active;
        RenderTexture.active = baked;
        GL.Clear(false, true, Color.clear);
        Graphics.Blit(source, baked, material);
        RenderTexture.active = active;
        return Cache[material] = baked;
    }

    private static void Clear()
    {
        foreach (var baked in Cache.Values)
        {
            baked.Release();
            Object.Destroy(baked);
        }

        Cache.Clear();
        _bytes = 0;
    }
}