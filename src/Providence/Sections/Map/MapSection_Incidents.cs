using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>Fires a storyteller incident at the map, the way the dev menu's incident actions do.</summary>
public class MapSection_Incidents() : SectionWorker<Map>("Incidents", SectionCategory.General)
{
    public override int Order => 30;

    public override bool ShowFor(object obj)
    {
        return obj is Map;
    }

    public override void DrawSectionContents(UIBranch b, Map t, IEditorContext ctx)
    {
        b.Button("Fire incident...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: _ => OpenTable(t, ctx), style: Box().SelfStart());
    }

    private static void OpenTable(Map map, IEditorContext ctx)
    {
        Find.WindowStack.Add(new Window_Table<IncidentDef>(
            [.. DefDatabase<IncidentDef>.AllDefs.Where(def => def.TargetAllowed(map)).OrderBy(def => def.label)],
            [
                TableColumn<IncidentDef>.Text("Incident", def => CrumbInfo.Label(def), TableColumnWidth.Fill(3f),
                    comparison: StringComparison.CurrentCultureIgnoreCase),
                TableColumn<IncidentDef>.Text("Category", def => def.category?.LabelCap ?? "",
                    TableColumnWidth.Fixed(120f), ColoredText.SubtleGrayColor),
                TableColumn<IncidentDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                    TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor)
            ],
            ctx.Window,
            "Fire incident",
            [
                new RowFilter_DefContentSource<IncidentDef>(),
                new RowFilter_Property<IncidentDef>("Category", def => def.category?.LabelCap.ToString())
            ],
            CrumbInfo.Label,
            onRowHover: (r, def) => TooltipHandler.TipRegion(r, def.description),
            onApply: def => Fire(def, map)));
    }

    // Like the dev menu: forced, and with the storyteller's own points for the ones that scale.
    private static void Fire(IncidentDef def, Map map)
    {
        var parms = StorytellerUtility.DefaultParmsNow(def.category, map);
        parms.forced = true;
        if (def.pointsScaleable)
            parms = Find.Storyteller.storytellerComps
                .First(c => c is StorytellerComp_OnOffCycle || c is StorytellerComp_RandomMain)
                .GenerateParms(def.category, parms.target);

        if (!def.Worker.TryExecute(parms))
            Messages.Message($"{CrumbInfo.Label(def)} could not be fired here.", MessageTypeDefOf.RejectInput, false);
    }
}
