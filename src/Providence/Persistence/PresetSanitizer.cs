using System.Xml;

namespace Providence;

/// <summary>
///     Removes what a preset cannot resolve from its XML before the game reads it, so the load does not have to patch
///     the game or put up with its error logs. Only what is tied to the world the pawn was saved from is touched.
/// </summary>
public static class PresetSanitizer
{
    /// <param name="root">The preset's root element, holding the <c>pawn</c> node.</param>
    public static void Sanitize(XmlNode root)
    {
        if (root["pawn"] is not { } pawn) return;

        // The faction is set from the PawnIdentity after loading. Vanilla would look the saved load ID up in the
        // current world, in LoadingVars and again in ResolvingCrossRefs, and would overwrite what is set in between.
        if (pawn["faction"] is { } faction) faction.InnerText = "null";

        // Ideos are references into the saved world and come back null. Vanilla logs an error for every null in
        // previousIdeos, and a null exposure entry could be rolled as a baby's ideo later.
        if (pawn["ideo"] is { } ideo)
        {
            Clear(ideo["previousIdeos"]);
            Clear(ideo["babyIdeoExposure"]);
        }

        // Anything a precept gave the pawn (a ritual ability, a thought caused by a belief) points at a precept that is
        // not here. Dropping the whole entry beats loading it with a null source that its tooltip then dereferences.
        var tied = pawn.SelectNodes(".//li[sourcePrecept]");
        if (tied == null) return;
        foreach (var entry in tied.Cast<XmlNode>().ToList())
            if (entry["sourcePrecept"]?.InnerText is { Length: > 0 } precept && precept != "null")
                entry.ParentNode?.RemoveChild(entry);
    }

    private static void Clear(XmlNode? list)
    {
        if (list == null) return;
        foreach (var entry in list.ChildNodes.Cast<XmlNode>().ToList()) list.RemoveChild(entry);
    }
}
