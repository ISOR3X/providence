using UnityEngine;
using Verse;

namespace Void.Native;

/// <summary>
///     Context used for calculating the size of a leaf.
///     Modifying context marks a leaf dirty.
///     TODO: Rename to something more befitting of the function, e.g. MeasureSpec.
/// </summary>
public record LeafContext
{
    public GameFont fontSize = GameFont.Small;

    public string? text;
    public TextAnchor textAnchor = TextAnchor.UpperLeft;
    public bool textWrap = true;

    /// <summary>
    ///     Hash of what decides the measured size (text, font and wrapping; not the anchor), which the native side
    ///     caches measurements by. 0 when there is nothing to measure. A 64-bit FNV-1a hash, so equal content always
    ///     gives the same value (string.GetHashCode does not, between runs) and collisions are not a practical concern.
    /// </summary>
    internal ulong MeasureHash()
    {
        if (text == null) return 0;

        var hash = 14695981039346656037UL;
        hash = (hash ^ (ulong)fontSize) * 1099511628211UL;
        hash = (hash ^ (textWrap ? 1UL : 0UL)) * 1099511628211UL;
        foreach (var c in text) hash = (hash ^ c) * 1099511628211UL;
        // 0 means "not measured" on the native side.
        return hash == 0 ? 1 : hash;
    }
}
