using UnityEngine;
using Verse;

namespace Void;

/// <summary>
///     How a node's text looks, with everything filled in: what its own style sets, and otherwise what its parent has.
///     Backgrounds are not text and are not inherited.
/// </summary>
public readonly record struct TextStyle(Color Color, GameFont Font, TextAnchor Anchor, bool Wrap)
{
    /// <summary>What the root of a tree starts from.</summary>
    public static TextStyle Default => new(UnityEngine.Color.white, GameFont.Small, TextAnchor.UpperLeft, true);

    /// <summary>This style, with what <paramref name="style" /> sets in its place.</summary>
    internal TextStyle With(Style? style)
    {
        return style == null
            ? this
            : new TextStyle(style.color ?? Color, style.fontSize ?? Font, style.textAnchor ?? Anchor,
                style.wordWrap ?? Wrap);
    }
}
