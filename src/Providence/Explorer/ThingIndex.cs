using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace Providence;

/// <summary>
///     Which defs each kind of thing on a map has things of, sorted by label. Rebuilt from all the map's things at most
///     once a second, so a def that appears or runs out shows up a little late; the counts are always live.
/// </summary>
internal sealed class ThingIndex
{
    public enum Kind
    {
        Buildings,
        Items,
        Plants,
        Corpses,
        Filth,
        Other
    }

    private const int RefreshFrames = 60;

    public static readonly Kind[] Kinds = (Kind[])Enum.GetValues(typeof(Kind));

    private static readonly ConditionalWeakTable<Map, ThingIndex> Indexes = new();

    private readonly Dictionary<Kind, List<ThingDef>> _defs = [];
    private readonly Map _map;
    /// <summary>The frame the index was last built in; null until the first build.</summary>
    private int? _builtFrame;

    private ThingIndex(Map map)
    {
        _map = map;
        foreach (var kind in Kinds) _defs[kind] = [];
    }

    public static ThingIndex For(Map m)
    {
        return Indexes.GetValue(m, map => new ThingIndex(map));
    }

    public static string Label(Kind kind)
    {
        return kind == Kind.Other ? "Other things" : kind.ToString();
    }

    public static ExplorerFilter FilterOf(Kind kind)
    {
        return kind switch
        {
            Kind.Buildings => ExplorerFilter.Buildings,
            Kind.Items => ExplorerFilter.Items,
            Kind.Plants => ExplorerFilter.Plants,
            Kind.Corpses => ExplorerFilter.Corpses,
            Kind.Filth => ExplorerFilter.Filth,
            _ => ExplorerFilter.OtherThings
        };
    }

    /// <summary>The kind a def's things are listed under, or null for pawns, which have groups of their own.</summary>
    public static Kind? KindOf(ThingDef def)
    {
        if (def.category == ThingCategory.Pawn) return null;
        if (def.IsCorpse) return Kind.Corpses;
        if (def.IsFilth) return Kind.Filth;
        if (def.IsPlant) return Kind.Plants;
        if (def.IsBuildingArtificial) return Kind.Buildings;
        if (def.EverHaulable) return Kind.Items;
        return Kind.Other;
    }

    /// <summary>A group of item defs, by the category the game files them under.</summary>
    public sealed record ItemCategory(string Key, string Label, List<ThingDef> Defs);

    private List<ItemCategory> _itemCategories = [];

    /// <summary>The categories the items on the map fall in, sorted by label; each with its defs, sorted by label.</summary>
    public List<ItemCategory> ItemCategories()
    {
        DefsOf(Kind.Items);
        return _itemCategories;
    }

    /// <summary>
    ///     The category just under the root that the def is in (Weapons, Apparel, Foods...). "Items" itself is a catch-all
    ///     for odd things, so for those it is the next one down (Body parts, Books, Techprints...).
    /// </summary>
    private static (string key, string label) CategoryOf(ThingDef def)
    {
        if (def.FirstThingCategory is not { } first) return ("", "Other");

        // The def's category, then its parents up to the root, which is last.
        var path = new List<ThingCategoryDef> { first };
        path.AddRange(first.Parents);
        var top = path.Count >= 2 ? path[^2] : path[0];
        if (top.defName == "Items" && path.Count >= 3) top = path[^3];
        var label = top.LabelCap.ToString();
        return (top.defName, label.NullOrEmpty() ? top.defName : label);
    }

    public List<ThingDef> DefsOf(Kind kind)
    {
        if (_builtFrame is not { } built || Time.frameCount - built >= RefreshFrames) Rebuild();
        return _defs[kind];
    }

    private void Rebuild()
    {
        _builtFrame = Time.frameCount;
        foreach (var list in _defs.Values) list.Clear();

        var seen = new HashSet<ThingDef>();
        foreach (var thing in _map.listerThings.AllThings)
        {
            if (!seen.Add(thing.def) || KindOf(thing.def) is not { } kind) continue;
            _defs[kind].Add(thing.def);
        }

        foreach (var list in _defs.Values) list.SortBy(d => d.label.NullOrEmpty() ? d.defName : d.label);

        _itemCategories =
        [
            .. _defs[Kind.Items].GroupBy(CategoryOf)
                .Select(g => new ItemCategory(g.Key.key, g.Key.label, [.. g]))
                .OrderBy(c => c.Label)
        ];
    }
}
