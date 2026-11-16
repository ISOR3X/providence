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
            if (t.Map == Find.CurrentMap)
                b3.Button("Jump to", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => CameraJumper.TryJumpAndSelect(t));
            
            if (CanTeleport(t))
                b3.Button("Teleport to...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => BeginTeleport(t, ctx));
            }, style: Row(GenUI.GapTiny));
            

        }, style: Column(GenUI.GapTiny));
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

/// <summary>Shown, not changed: the life stage follows from the age.</summary>
public class PawnSection_Lifestage() : SectionWorker<Pawn>("Life stage", SectionCategory.General)
{
    public override int Order => 40;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { ageTracker: not null };
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var stage = t.DevelopmentalStage;
        b.LabeledWidget("Life stage",
            b2 =>
            {
                b2.Button(stage.ToString().ReadableCamelCase(), stage.Icon().Texture, disabled: true,
                    style: Box().Width(StandardComponentSize.ButtonWidth_Default));
            }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }
}

public class PawnSection_Xenotype() : SectionWorker<Pawn>("Xenotype", SectionCategory.General)
{
    public override int Order => 50;

    public override bool ShowFor(object obj)
    {
        return ModsConfig.BiotechActive && obj is Pawn { genes: not null } p && p.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.LabeledWidget("Xenotype", b2 => b2.Button(t.genes.XenotypeLabelCap, t.genes.XenotypeIcon,
            onClick: _ => OpenTable(t, ctx), style: Box().Width(180f)), labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    private static void OpenTable(Pawn pawn, IEditorContext ctx)
    {
        Find.WindowStack.Add(new Window_Table<XenotypeDef>(
            DefDatabase<XenotypeDef>.AllDefsListForReading,
            [
                new TableColumn<XenotypeDef>("", (cell, def) => cell.Icon(def.Icon))
                    { Width = TableColumnWidth.Fixed(28f) },
                TableColumn<XenotypeDef>.Text("Xenotype", def => def.LabelCap,
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<XenotypeDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Xenotype",
            [new RowFilter_DefContentSource<XenotypeDef>()],
            def => def.LabelCap,
            () => pawn.genes.Xenotype,
            onRowHover: (r, def) => TooltipHandler.TipRegion(r, def.description),
            onApply: def => pawn.genes.SetXenotype(def),
            // A custom xenotype has no def, but it does have a name.
            noCurrentLabel: () => pawn.genes.XenotypeLabelCap));
    }
}