using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Providence;

public static class CrumbInfo
{
    public static string Label(object o)
    {
        return o switch
        {
            Game => "Game",
            MockObject => "Mock object",
            Map m => m.info.parent.LabelShortCap,
            World w => w.info.name,
            Faction f => f.Name,
            Pawn p => p.LabelShortCap,
            Thing t => t.LabelShortCap,
            _ => o.ToString() ?? o.GetType().Name
        };
    }

    public static object? Parent(object o)
    {
        return o switch
        {
            Game or MockObject => null,
            World => Current.Game,
            Faction => Find.World,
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

    /// <summary>
    ///     What the explorer shows under <paramref name="o" />, as named groups ("Maps", "Inventory"). Groups are listed
    ///     even when empty, so the tree keeps its shape; their items are only enumerated when the group is open.
    /// </summary>
    public static IEnumerable<(string Label, Func<IEnumerable<object>> Items)> Groups(object o)
    {
        switch (o)
        {
            case Game g:
                yield return ("Maps", () => g.Maps);
                if (g.World != null) yield return ("World", () => [g.World]);
                break;
            case World w:
                yield return ("Factions", () => w.factionManager.AllFactions);
                yield return ("World pawns", () => w.worldPawns.AllPawnsAliveOrDead);
                break;
            case Map m:
                yield return ("Pawns", () => m.mapPawns.AllHumanlike);
                break;
            case Pawn { RaceProps.Humanlike: true } p:
                yield return ("Inventory", () => (IEnumerable<Thing>?)p.inventory?.innerContainer ?? []);
                yield return ("Equipment", () => p.equipment?.AllEquipmentListForReading ?? []);
                yield return ("Apparel", () => p.apparel?.WornApparel ?? []);
                break;
        }
    }

    public static IEnumerable<object> Ancestry(object o)
    {
        for (var p = Parent(o); p != null; p = Parent(p))
            yield return p;
    }
}