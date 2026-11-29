using UnityEngine;
using Verse;

namespace Void;

/// <summary>
///     Context used for calculating the size of a leaf.
///     A leaf is measured again when its context differs from the one it had in the previous frame.
///     What is left unset comes from the node's <see cref="TextStyle" /> once the frame is built.
///     TODO: Rename to something more befitting of the function, e.g. MeasureSpec.
/// </summary>
public readonly record struct LeafContext
{
    public GameFont? fontSize { get; init; }

    public string? text { get; init; }
    public bool? textWrap { get; init; }

    /// <summary>
    ///     Hash of what decides the measured size (text, font and wrapping), which the native side caches measurements
    ///     by. 0 when there is nothing to measure. A 64-bit FNV-1a hash, so equal content always gives the same value
    ///     (string.GetHashCode does not, between runs) and collisions are not a practical concern.
    /// </summary>
    /// <param name="environment">What else decides a size: see <see cref="Native.Measurer.Environment" />.</param>
    internal ulong MeasureHash(ulong environment)
    {
        if (text == null) return 0;

        var hash = (14695981039346656037UL ^ environment) * 1099511628211UL;
        hash = (hash ^ (ulong)(fontSize ?? GameFont.Small)) * 1099511628211UL;
        hash = (hash ^ (textWrap ?? true ? 1UL : 0UL)) * 1099511628211UL;
        foreach (var c in text) hash = (hash ^ c) * 1099511628211UL;
        // 0 means "not measured" on the native side.
        return hash == 0 ? 1 : hash;
    }
}