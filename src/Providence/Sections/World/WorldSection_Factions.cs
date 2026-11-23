using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Every faction in the world, with its type, main ideology and leader, and a View button. How the factions stand
///     with each other is edited on the faction itself (see <see cref="FactionSection_Relations" />).
/// </summary>
public class WorldSection_Factions() : SectionWorker<World>("Factions", SectionCategory.General)
{
    private const float RowHeight = 28f;

    public override void DrawSectionContents(UIBranch b, World w, IEditorContext ctx)
    {
        var factions = w.factionManager.AllFactionsListForReading;
        if (factions.Count == 0)
        {
            b.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
            return;
        }

        b.Table(factions, GetColumns(ctx), RowHeight, f => f.GetUniqueLoadID(),
            onRowHover: (r, f) => TooltipHandler.TipRegion(r, Tooltip(f)),
            style: TableMaxRows(10, RowHeight));
    }

    private static IReadOnlyList<TableColumn<Faction>> GetColumns(IEditorContext ctx)
    {
        return
        [
            TableColumns.FactionIcon<Faction>("", f => f, size: ComponentSize.Large),
            TableColumn<Faction>.Text("Faction", CrumbInfo.Label, TableColumnWidth.Fill(3f), sortable: true),
            TableColumn<Faction>.Text("Type", f => f.def.LabelCap.ToString(), TableColumnWidth.Fill(3f),
                ColoredText.SubtleGrayColor, sortable: true),
            TableColumns.IdeoIcon<Faction>("Ideology", f => f.ideos?.PrimaryIdeo),
            TableColumns.PawnPreview("Leader", (Faction f) => f.leader, ctx, TableColumnWidth.Fixed(120f)),
            TableColumns.ViewButton<Faction>(ctx, f => f)
        ];
    }

    // As on the factions tab (FactionUIUtility.DrawFactionRow).
    private static string Tooltip(Faction f)
    {
        return $"{f.Name.Colorize(ColoredText.TipSectionTitleColor)}\n{f.def.LabelCap}\n\n{f.def.Description}";
    }
}