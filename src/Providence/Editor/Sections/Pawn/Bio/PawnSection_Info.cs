using Providence;
using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>What the pawn's health, mood and so on say right now, as on the inspect pane.</summary>
public class PawnSection_Info() : SectionWorker<Pawn>("Info", SectionCategory.General)
{
    private static readonly Style WidgetStyle = Box().Size(93f, 16f).FlexNone();

    public override bool ShowFor(object obj)
    {
        return obj is Pawn;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            b2.Div(row =>
            {
                Widget(row, InspectPaneFiller.DrawHealth, t);
                if (t.IsGhoul && t.needs?.food != null) Widget(row, InspectPaneFiller.DrawHunger, t);
                else Widget(row, InspectPaneFiller.DrawMood, t);
                if (t is { timetable: not null, IsPrisonerOfColony: false })
                    Widget(row, InspectPaneFiller.DrawTimetableSetting, t);
                if (t.needs?.energy != null) Widget(row, InspectPaneFiller.DrawMechEnergy, t);
            }, style: Row(new TaffyAxes(GenUI.GapSmall, GenUI.GapTiny)).FlexWrap());
            b2.Text(InspectString(t));

            b2.Div(b3 =>
            {
                // Only on the map being viewed: with no map open (the scenario editor) both sides are null.
                if (Find.CurrentMap != null && t.Map == Find.CurrentMap)
                    b3.Button("Jump to", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                        onClick: _ => CameraJumper.TryJumpAndSelect(t));

                var options = PlacementOptions(t, ctx);
                if (options.Count > 0)
                    b3.Button("Teleport to...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                        onClick: _ => Find.WindowStack.Add(new FloatMenu(options)));
            }, style: Row(GenUI.GapTiny));
        }, style: Column(GenUI.GapTiny));
    }

    /// <summary>
    ///     Where the pawn can go, leaving out where it already is and what the game is not in the state for (no map open,
    ///     no scenario editor). At most four entries: with several caravans they share one that opens a second menu.
    /// </summary>
    private static List<FloatMenuOption> PlacementOptions(Pawn pawn, IEditorContext ctx)
    {
        List<FloatMenuOption> options = [];
        if (CanTeleport(pawn))
            options.Add(new FloatMenuOption(pawn.Spawned && pawn.Map != Find.CurrentMap ? "Its map" : "Current map",
                () => BeginTeleport(pawn, ctx)));

        if (PawnPlacement.CanBecomeWorldPawn(pawn))
            options.Add(new FloatMenuOption("World pawns", () => PawnPlacement.MakeWorldPawn(pawn)));

        if (PawnPlacement.CanBecomeStartingPawn(pawn, true))
            options.Add(new FloatMenuOption("Starting pawns", () => PawnPlacement.MakeStartingPawn(pawn, true)));

        if (PawnPlacement.CanBecomeStartingPawn(pawn, false))
            options.Add(new FloatMenuOption("Left behind", () => PawnPlacement.MakeStartingPawn(pawn, false)));

        if (PawnPlacement.CanJoinCaravan(pawn))
        {
            var caravans = PawnPlacement.OtherCaravans(pawn).ToList();
            if (caravans.Count == 1)
                options.Add(new FloatMenuOption($"Caravan ({caravans[0].LabelCap})",
                    () => PawnPlacement.JoinCaravan(pawn, caravans[0])));
            else
                options.Add(new FloatMenuOption("Caravan...", () => Find.WindowStack.Add(new FloatMenu([
                    .. caravans.Select(c => new FloatMenuOption(c.LabelCap, () => PawnPlacement.JoinCaravan(pawn, c)))
                ]))));
        }

        return options;
    }

    /// <summary>
    ///     A spawned pawn can be moved on its map. A living world pawn (free, in a caravan and so on) is spawned onto the
    ///     map in view, so that needs a map to be open.
    /// </summary>
    private static bool CanTeleport(Pawn pawn)
    {
        if (pawn.Spawned) return true;
        return pawn is { Dead: false, Destroyed: false } && Find.CurrentMap != null && Find.WorldPawns.Contains(pawn);
    }

    /// <summary>
    ///     Closes the editor so the map is clickable, lets the user pick a cell, and opens the editor again afterwards,
    ///     also when the targeting is cancelled. From the world view it first goes back to the map, since a cell can
    ///     only be picked there.
    /// </summary>
    private static void BeginTeleport(Pawn pawn, IEditorContext ctx)
    {
        // A spawned pawn moves on its own map, a world pawn arrives on the one in view.
        var map = pawn.Map ?? Find.CurrentMap;
        if (map == null) return;

        ctx.Window.Close();
        // Show that map, as there is nowhere else to click: the pawn's own map, or the map in view if the world is.
        if (Find.CurrentMap != map || WorldRendererUtility.WorldRendered)
            CameraJumper.TryJump(pawn.Spawned ? pawn.Position : map.Center, map);

        Find.Targeter.BeginTargeting(TargetingParameters.ForCell(),
            target => Teleport(pawn, map, target.Cell),
            _ => { },
            target => target.Cell.InBounds(map) && target.Cell.Standable(map),
            actionWhenFinished: () => Find.WindowStack.Add(new Window_Editor()));
    }

    private static void Teleport(Pawn pawn, Map map, IntVec3 cell)
    {
        if (pawn.Spawned && pawn.Map == map)
        {
            pawn.Position = cell;
            pawn.Notify_Teleported();
            return;
        }

        // The pawn went elsewhere while picking (died, was spawned on another map): leave it.
        if (pawn.Spawned || pawn.Dead || pawn.Destroyed)
        {
            Messages.Message("Providence: the pawn can no longer be teleported here.", MessageTypeDefOf.RejectInput,
                false);
            return;
        }

        // A caravan member is also a world pawn, but the caravan keeps its own list. Spawning removes it from the
        // world pawns itself.
        pawn.GetCaravan()?.RemovePawn(pawn);
        GenSpawn.Spawn(pawn, cell, map);
    }

    private static void Widget(UIBranch b, Action<WidgetRow, Pawn> draw, Pawn pawn)
    {
        b.Div(draw: r => draw(new WidgetRow(r.x, r.y), pawn), style: WidgetStyle);
    }

    private static string InspectString(Pawn pawn)
    {
        var text = pawn.GetInspectString();
        var low = pawn.GetInspectStringLowPriority();
        if (low.NullOrEmpty()) return text;
        return text.NullOrEmpty() ? low : text.TrimEndNewlines() + "\n" + low;
    }
}
