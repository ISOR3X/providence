using Providence.Components;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Every faction in the world, with its type, main ideology and leader, and a View button. How the factions stand
///     with each other is edited on the faction itself (see <see cref="FactionSection_Relations" />).
/// </summary>
public class WorldSection_Factions() : SectionWorker<World>("Factions", SectionCategory.Links)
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

        b.Table(factions, GetColumns(ctx), RowHeight, 10, f => f.GetUniqueLoadID(),
            onRowHover: (r, f) => TooltipHandler.TipRegion(r, Tooltip(f)), sortable: true);
    }

    private static IReadOnlyList<TableColumn<Faction>> GetColumns(IEditorContext ctx)
    {
        return
        [
            new TableColumn<Faction>("", (cell, f) =>
            {
                var (icon, color) = CrumbInfo.Icon(f);
                if (icon != null) cell.Icon(icon, color, ComponentSize.Large);
            }) { Width = TableColumnWidth.Fixed(36f) },
            TableColumn<Faction>.Text("Faction", CrumbInfo.Label, TableColumnWidth.Fill(3f)),
            TableColumn<Faction>.Text("Type", f => f.def.LabelCap.ToString(), TableColumnWidth.Fill(3f),
                ColoredText.SubtleGrayColor),
            new TableColumn<Faction>("Ideology", DrawIdeo)
            {
                Width = TableColumnWidth.Fixed(120f),
                OnCellHover = (r, f) =>
                {
                    var ideo = MainIdeo(f);
                    if (ideo == null) return;
                    TooltipHandler.ClearTooltipsFrom(r);
                    TooltipHandler.TipRegion(r, IdeoTooltip(ideo));
                },
                Align = TableCellAlign.Center,
                // Factions without one sort first (empty), as they show "-".
                Sort = (a, b) => string.Compare(IdeoName(a), IdeoName(b), StringComparison.CurrentCultureIgnoreCase)
            },
            TableColumns.PawnPreview<Faction>("Leader", f => f.leader) { },
            new TableColumn<Faction>("Leader", (cell, f) => DrawLeader(cell, f, ctx))
            {
                Width = TableColumnWidth.Fixed(120f),
                Align = TableCellAlign.Center,
                OnCellHover = (r, f) =>
                {
                    if (f.leader != null)
                    {
                        TooltipHandler.ClearTooltipsFrom(r);
                        UIUtility.ThingIconPreview(r, f.leader, scale: 1f);
                    }
                },
                Sort = (a, b) => string.Compare(LeaderName(a), LeaderName(b), StringComparison.CurrentCultureIgnoreCase)
            },
            new TableColumn<Faction>("", (cell, f) => cell.Button("View", variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, onClick: _ => ctx.Navigate(f), id: "view"))
                { Width = TableColumnWidth.Fixed(64f) }
        ];
    }

    // Without the Ideology DLC the factions have no ideoligions.
    private static Ideo? MainIdeo(Faction f)
    {
        return f.ideos?.PrimaryIdeo;
    }

    private static string IdeoName(Faction f)
    {
        return MainIdeo(f)?.name ?? "";
    }

    private static string LeaderName(Faction f)
    {
        return f.leader?.LabelShortCap ?? "";
    }

    private static void DrawIdeo(UIBranch cell, Faction f)
    {
        var ideo = MainIdeo(f);
        if (ideo == null)
        {
            cell.Text("-", Box().TextColor(ColoredText.SubtleGrayColor));
            return;
        }

        cell.Icon(ideo.Icon, ideo.Color);
        // cell.Text(ideo.name);
    }

    private static void DrawLeader(UIBranch cell, Faction f, IEditorContext ctx)
    {
        cell.Div(b2 =>
        {
            var leader = f.leader;
            if (leader == null)
            {
                b2.Text("-", Box().TextColor(ColoredText.SubtleGrayColor));
                return;
            }
            
            b2.PawnPortrait(leader,
                cameraOffset: leader.RaceProps.Humanlike ? new Vector3(0f, 0f, 0.35f) : default,
                zoom: leader.RaceProps.Humanlike ? 2f : 1f, renderHeadgear: false,
                style: Box().Size(RowHeight - 2f, RowHeight - 2f));

            // cell.Button(leader.LabelShortCap, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
            // onClick: _ => ctx.Navigate(leader), id: "leader");
        });
    }

    private static string IdeoTooltip(Ideo ideo)
    {
        var tip = ideo.name.Colorize(ColoredText.TipSectionTitleColor);
        if (ideo.culture != null) tip += $"\n{ideo.culture.LabelCap}";
        if (!ideo.memes.NullOrEmpty())
            tip += "\n" + string.Join(", ", ideo.memes.Select(m => m.LabelCap.ToString()));
        if (!ideo.description.NullOrEmpty())
            tip += $"\n\n{ideo.description}".Colorize(ColoredText.SubtleGrayColor);
        return tip;
    }

    // As on the factions tab (FactionUIUtility.DrawFactionRow).
    private static string Tooltip(Faction f)
    {
        return $"{f.Name.Colorize(ColoredText.TipSectionTitleColor)}\n{f.def.LabelCap}\n\n{f.def.Description}";
    }
}