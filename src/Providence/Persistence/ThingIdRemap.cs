using System.Text.RegularExpressions;
using System.Xml;

namespace Providence;

/// <summary>
///     Gives every thing in a preset (the pawn, its apparel, its items) a new id in the XML, before the game reads it.
///     <para>
///         The game compares things by id, and a preset loaded into the game it was saved from carries the ids of the
///         live originals. Code that runs while the pawn is being read (a hediff marking the pawn's portrait dirty, say)
///         would find the original's entry in a cache and take it over, and the cache is wrong once the loaded pawn gets
///         its own id later. With a new id from the start, the loaded pawn is never mistaken for the original.
///     </para>
///     <para>
///         A thing's id is saved as <c>&lt;id&gt;Human825&lt;/id&gt;</c> beside its <c>&lt;def&gt;</c>, and referred to as
///         <c>Thing_Human825</c>, so every text that is one of those is replaced together.
///     </para>
/// </summary>
public static class ThingIdRemap
{
    private static readonly Regex Number = new(@"\d+$", RegexOptions.Compiled);

    /// <param name="root">The preset's root element.</param>
    /// <param name="nextId">The game's next unused thing id.</param>
    public static void Apply(XmlNode root, Func<int> nextId)
    {
        var renames = new Dictionary<string, string>();
        foreach (var node in root.SelectNodes("//id")!.Cast<XmlNode>())
        {
            var def = node.ParentNode?["def"]?.InnerText;
            var id = node.InnerText;
            if (string.IsNullOrEmpty(def) || !id.StartsWith(def) || !Number.IsMatch(id) || renames.ContainsKey(id))
                continue;

            renames[id] = def + nextId();
        }

        if (renames.Count == 0) return;

        foreach (var text in root.SelectNodes("//text()")!.Cast<XmlNode>())
        {
            var value = text.Value!;
            if (renames.TryGetValue(value, out var renamed)) text.Value = renamed;
            else if (value.StartsWith("Thing_") && renames.TryGetValue(value["Thing_".Length..], out renamed))
                text.Value = "Thing_" + renamed;
        }
    }
}
