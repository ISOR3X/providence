using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using static Void.Styles;

namespace Providence.Components;

public static class PawnPortraitComponent
{
    private static readonly StyleCache<float> BaseStyles = new(size => Box().Width(size).Height(size).FlexNone());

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