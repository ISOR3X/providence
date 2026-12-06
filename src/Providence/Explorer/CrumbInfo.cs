using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Providence;

public static class CrumbInfo
{
    /// <summary>
    ///     Never empty: some defs have no label (invisible and technical things), so those fall back to the defName.
    /// </summary>
    public static string Label(object o)
    {
        var label = o switch
        {
            Game => "Game",
            MockObject => "Mock object",
            Map m => m.info.parent.LabelShortCap,
            World w => w.info.name,
            Faction f => f.Name,
            WorldObject wo => wo.LabelCap,
            Pawn p => p.LabelShortCap,
            Thing t => t.LabelShortCap,
            // The part tells apart the same hediff on several (an injury on each arm).
            Hediff h => h.Part != null ? $"{h.LabelCap} ({h.Part.LabelCap})" : h.LabelCap,
            _ => o.ToString()
        };
        if (!label.NullOrEmpty()) return label!;
        return o is Thing thing ? thing.def.defName : o.GetType().Name;
    }

    /// <summary>A def's label, or its defName when it has none.</summary>
    public static string Label(Def def)
    {
        string label = def.LabelCap;
        return label.NullOrEmpty() ? def.defName : label;
    }

    /// <summary>Whether the pawn is one being set up on the Create character page.</summary>
    private static bool IsStarting(Pawn p)
    {
        return Current.Game != null && ExplorerGroup.StartingPawns(Current.Game).Contains(p);
    }

    public static object? Parent(object o)
    {
        return o switch
        {
            Game or MockObject => null,
            World => Current.Game,
            Faction => Find.World,
            Pawn p when IsStarting(p) => Current.Game,
            // Listed under the world pawns, wherever its corpse lies.
            Pawn p when !p.Spawned && Find.World.worldPawns.Contains(p) => Find.World,
            Pawn p => (object?)p.MapHeld ?? Find.World,
            Thing t => (object?)ThingOwnerUtility.GetAnyParent<Pawn>(t) ?? (object?)t.MapHeld ?? Find.World,
            Map => Current.Game,
            // Not in the object explorer, so only reached from the pawn's hediffs; no siblings either (a long list).
            Hediff h => h.pawn,
            _ => null
        };
    }

    public static IEnumerable<object>? Siblings(object o)
    {
        return o switch
        {
            Faction => Find.World.factionManager.AllFactions,
            Pawn p when IsStarting(p) => ExplorerGroup.StartingPawns(Current.Game),
            Pawn p when !p.Spawned && Find.World.worldPawns.Contains(p) => Find.World.worldPawns.AllPawnsAliveOrDead,
            Pawn p => p.MapHeld?.mapPawns.AllHumanlike ?? Find.World.worldPawns.AllPawnsAliveOrDead,
            // Held things only for now.
            Thing { Spawned: false, ParentHolder: { } holder } => holder.GetDirectlyHeldThings(),
            Map => Current.Game.Maps,
            _ => null
        };
    }

    public static (Texture?, Color) Icon(object o, float size = 32f)
    {
        return o switch
        {
            Thing t => ThingIcon(t, size),
            Faction f => (f.def.FactionIcon, f.def.colorSpectrum.NullOrEmpty() ? Color.white : f.def.colorSpectrum[0]),
            Map { Parent: { } wo } => (wo.ExpandingIcon ?? Widgets.PlaceholderIconTex, WorldObjectIconColor(wo)),
            _ => (null, Color.white)
        };
    }

    // Vanilla's ExpandingIconColor dereferences Material, which is null for invisible world objects
    // such as PocketMapParent.
    private static Color WorldObjectIconColor(WorldObject wo)
    {
        return wo.def.expandingIconColor ?? (wo.Material != null ? wo.Material.color : Color.white);
    }

    private static (Texture?, Color) ThingIcon(Thing t, float size)
    {
        var tex = Widgets.GetIconFor(t, new Vector2(size, size), null, false,
            out _, out _, out _, out var color, out _);
        return (tex, color);
    }

    /// <summary>
    ///     Whether the object is still in the game. A removed hediff or a destroyed thing is still an object (nothing
    ///     frees it, and a weak reference only goes once the collector runs), so this is how history and the editor
    ///     tell it is gone.
    /// </summary>
    public static bool IsValid(object o)
    {
        return o switch
        {
            Hediff h => h.pawn?.health?.hediffSet?.hediffs.Contains(h) == true,
            // A pawn that died or left the map is destroyed too, yet lives on in the world pawns (or in its corpse).
            Pawn p => !p.Discarded && (!p.Destroyed || p.Corpse != null || Find.WorldPawns.Contains(p)),
            Thing t => !t.Destroyed && !t.Discarded,
            _ => true
        };
    }

    /// <summary>The object itself if it is still there, else the closest ancestor that is.</summary>
    public static object? NearestValid(object o)
    {
        return IsValid(o) ? o : Ancestry(o).FirstOrDefault(IsValid);
    }

    public static IEnumerable<object> Ancestry(object o)
    {
        for (var p = Parent(o); p != null; p = Parent(p))
            yield return p;
    }
}