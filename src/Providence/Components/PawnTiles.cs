using RimWorld;
using UnityEngine;
using Verse;
using Void;

namespace Providence.Components;

/// <summary>
///     A tile seen as a window on the pawn's world: <see cref="Layer" /> puts a mesh (a head, a beard) where the game
///     draws it, and what is outside the tile is cut off. Disposing ends the clip.
/// </summary>
public readonly struct TileView : IDisposable
{
    /// <summary>What the game draws a head in: a square of this many world units, which fills the tile at zoom 1.</summary>
    public const float MeshUnit = 1.5f;

    private readonly Rect _local;
    private readonly float _unit;
    private readonly float _viewZ;

    private TileView(Rect local, float unit, float viewZ)
    {
        (_local, _unit, _viewZ) = (local, unit, viewZ);
    }

    /// <param name="area">Where the tile is.</param>
    /// <param name="zoom">How many times closer than a head the size of the tile.</param>
    /// <param name="viewZ">The height in the world the tile looks at; the head is centered on 0, a beard below it.</param>
    public static TileView Begin(Rect area, float zoom, float viewZ)
    {
        GUI.BeginClip(area);
        return new TileView(new Rect(Vector2.zero, area.size), area.width * zoom / MeshUnit, viewZ);
    }

    public void Dispose()
    {
        GUI.EndClip();
    }

    /// <summary>
    ///     Draws a graphic seen from the front, with the material the game draws it with (see
    ///     <see cref="BakedMaterials" />). The mesh is this size, its center at this place in the world.
    /// </summary>
    public void Layer(Vector2 at, Vector2 size, Graphic? graphic)
    {
        if (graphic?.MatSouth is not { } material) return;
        var center = new Vector2(_local.center.x + at.x * _unit, _local.center.y - (at.y - _viewZ) * _unit);
        var rect = new Rect(center.x - size.x * _unit / 2f, center.y - size.y * _unit / 2f, size.x * _unit,
            size.y * _unit);
        using (new GUIColor(Color.white))
        {
            GUI.DrawTexture(rect, BakedMaterials.Of(material));
        }
    }
}

/// <summary>Whole heads and bodies for tiles, put together the way the game's render tree does.</summary>
public static class PawnTiles
{
    // What the game draws a tattoo with.
    private const float TattooOpacity = 0.8f;

    private static float HeadScale(Pawn pawn)
    {
        return ModsConfig.BiotechActive ? pawn.ageTracker.CurLifeStage.headSizeFactor ?? 1f : 1f;
    }

    /// <summary>
    ///     A head, with what is on it. Pass the pawn's own for what the tile does not change. A beard is left out of a pawn
    ///     that cannot grow one, as the game does. A face tattoo is masked to the pawn's own head type.
    /// </summary>
    public static void Head(TileView view, Pawn pawn, HeadTypeDef head, HairDef? hair = null, BeardDef? beard = null,
        TattooDef? faceTattoo = null)
    {
        var scale = HeadScale(pawn);
        view.Layer(Vector2.zero, scale * TileView.MeshUnit * Vector2.one, head.GetGraphic(pawn, pawn.story.SkinColor));

        if (faceTattoo is { noGraphic: false })
            view.Layer(Vector2.zero, scale * TileView.MeshUnit * Vector2.one, faceTattoo.GraphicFor(pawn, Ink(pawn)));

        if (beard is { noGraphic: false } && pawn.style.CanWantBeard)
        {
            var offset = head.beardOffset + beard.GetOffset(head, Rot4.South);
            view.Layer(new Vector2(offset.x, offset.z), head.beardMeshSize * scale,
                beard.GraphicFor(pawn, pawn.story.HairColor));
        }

        if (hair is { noGraphic: false })
            view.Layer(Vector2.zero, head.hairMeshSize * scale, hair.GraphicFor(pawn, pawn.story.HairColor));
    }

    /// <summary>A bare body, with a tattoo if given (masked to the pawn's own body type).</summary>
    public static void Body(TileView view, Pawn pawn, BodyTypeDef body, TattooDef? bodyTattoo = null)
    {
        var width = ModsConfig.BiotechActive
            ? pawn.ageTracker.CurLifeStage.bodyWidth ?? TileView.MeshUnit
            : TileView.MeshUnit;
        var size = width * Vector2.one;
        view.Layer(Vector2.zero, size,
            GraphicDatabase.Get<Graphic_Multi>(body.bodyNakedGraphicPath, ShaderUtility.GetSkinShader(pawn),
                Vector2.one, pawn.story.SkinColor));
        if (bodyTattoo is { noGraphic: false })
            view.Layer(Vector2.zero, size, bodyTattoo.GraphicFor(pawn, Ink(pawn)));
    }

    /// <summary>The game draws a tattoo in the pawn's skin color, a little see-through.</summary>
    private static Color Ink(Pawn pawn)
    {
        var skin = pawn.story.SkinColor;
        return new Color(skin.r, skin.g, skin.b, TattooOpacity);
    }
}
