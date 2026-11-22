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
            Pawn p => p.LabelShortCap,
            Thing t => t.LabelShortCap,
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
            Pawn p => (object?)p.MapHeld ?? Find.World,
            Thing t => (object?)ThingOwnerUtility.GetAnyParent<Pawn>(t) ?? (object?)t.MapHeld ?? Find.World,
            Map => Current.Game,
            _ => null
        };
    }

    public static IEnumerable<object>? Siblings(object o)
    {
        return o switch
        {
            Faction => Find.World.factionManager.AllFactions,
            Pawn p when IsStarting(p) => ExplorerGroup.StartingPawns(Current.Game),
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
            Map { Parent: { } wo } => (wo.ExpandingIcon ?? Widgets.PlaceholderIconTex, wo.ExpandingIconColor),
            _ => (null, Color.white)
        };
    }

    private static (Texture?, Color) ThingIcon(Thing t, float size)
    {
        var tex = Widgets.GetIconFor(t, new Vector2(size, size), null, false,
            out _, out _, out _, out var color, out _);
        return (tex, color);
    }

    public static IEnumerable<object> Ancestry(object o)
    {
        for (var p = Parent(o); p != null; p = Parent(p))
            yield return p;
    }
}