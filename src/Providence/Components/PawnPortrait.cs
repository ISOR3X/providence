using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using static Void.Styles;

namespace Providence.Components;

public static class PawnPortraitComponent
{
    private static readonly StyleCache<float> BaseStyles = new(size => Box().W(size).H(size).FlexNone());

    /// <summary>
    ///     How a portrait is framed to show little more than the head: a person is moved up and zoomed in on, an animal
    ///     is left whole. Drawn without headgear.
    /// </summary>
    public static (Vector3 Offset, float Zoom) HeadFraming(Pawn p)
    {
        return p.RaceProps.Humanlike ? (new Vector3(0f, 0f, 0.35f), 2f) : (default, 1f);
    }

    /// <summary>A pawn's head, for where a texture is wanted rather than a node.</summary>
    public static Texture HeadTexture(Pawn p, float size)
    {
        var (offset, zoom) = HeadFraming(p);
        return PortraitsCache.Get(p, new Vector2(size, size), Rot4.South, offset, zoom, renderHeadgear: false);
    }

    public static UINode PawnPortrait(this UIBranch b, Pawn p, Rot4? rot = null, Vector3 cameraOffset = default,
        float zoom = 1f, bool renderHeadgear = true, bool renderClothes = true, Style? style = null, string? id = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        var key = UIBranch.ResolveKey(id, file, line);

        var baseStyle = BaseStyles.Get(style?.height?.value ?? style?.width?.value ?? 64f);
        var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

        return b.Div(
            draw: r => GUI.DrawTexture(r,
                PortraitsCache.Get(p, r.size, rot ?? Rot4.South, cameraOffset, zoom, renderHeadgear: renderHeadgear,
                    renderClothes: renderClothes)),
            style: mergedStyle, id: key
        );
    }
}