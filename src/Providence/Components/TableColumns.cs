using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence.Components;

/// <summary>
///     Table columns that know about RimWorld things, shared by the tables of pawns and factions. Each takes a getter
///     for what the row holds, so any row type can use it.
/// </summary>
public static class TableColumns
{
    /// <summary>
    ///     The pawn's portrait, with a bigger preview on hover and a click that opens it when given a
    ///     <paramref name="ctx" />. "-" when there is no pawn. Sorted by name, rows without one first.
    /// </summary>
    public static TableColumn<TRow> PawnPreview<TRow>(string header, Func<TRow, Pawn?> getPawn,
        IEditorContext? ctx = null, TableColumnWidth? width = null, TableCellAlign? align = null)
    {
        return new TableColumn<TRow>(header, (cell, row) =>
        {
            var p = getPawn(row);
            if (p == null)
            {
                cell.Text("-", Box().TextColor(ColoredText.SubtleGrayColor));
                return;
            }

            cell.Div(b2 => b2.PawnPortrait(p,
                    cameraOffset: p.RaceProps.Humanlike ? new Vector3(0f, 0f, 0.35f) : default,
                    zoom: p.RaceProps.Humanlike ? 2f : 1f, renderHeadgear: false,
                    style: Box().Size(24f, 24f)));
        })
        {
            Width = width ?? TableColumnWidth.Fixed(36f),
            Align = align ?? TableCellAlign.Center,
            OnCellHover = (r, row) =>
            {
                var p = getPawn(row);
                if (p == null) return;
                TooltipHandler.ClearTooltipsFrom(r);
                UIUtility.ThingIconPreview(r, p, scale: 1f);
            },
            Sort = TableColumn<TRow>.ByText(row => getPawn(row)?.LabelShortCap ?? "")
        };
    }

    /// <summary>
    ///     A faction's icon, with its name on hover. <paramref name="allegiance" /> colours it by how the faction
    ///     stands with the player, otherwise it keeps the faction's own colour. A row without a faction shows the
    ///     placeholder icon.
    /// </summary>
    public static TableColumn<TRow> FactionIcon<TRow>(string header, Func<TRow, Faction?> getFaction,
        TableColumnWidth? width = null, TableCellAlign? align = null, bool allegiance = false,
        ComponentSize? size = null)
    {
        return new TableColumn<TRow>(header, (cell, row) =>
        {
            var texture = Widgets.PlaceholderIconTex;
            var color = Color.white;
            if (getFaction(row) is { } f)
            {
                texture = f.def.FactionIcon;
                color = allegiance ? f.AllegianceColor
                    : f.def.colorSpectrum.NullOrEmpty() ? Color.white : f.def.colorSpectrum[0];
            }

            cell.Icon(texture, color, size ?? ComponentSize.Default);
        })
        {
            Width = width ?? TableColumnWidth.Fixed(36f),
            Align = align ?? TableCellAlign.Center,
            OnCellHover = (r, row) =>
            {
                if (getFaction(row) is { } f) TooltipHandler.TipRegion(r, f.Name);
            },
            Sort = TableColumn<TRow>.ByText(row => getFaction(row)?.Name ?? "")
        };
    }

    /// <summary>
    ///     An ideoligion as its icon, with it described on hover. "-" without one (a faction or pawn may have none, and
    ///     there are none without the Ideology DLC). Sorted by the ideoligion's name.
    /// </summary>
    public static TableColumn<TRow> IdeoIcon<TRow>(string header, Func<TRow, Ideo?> getIdeo,
        TableColumnWidth? width = null, TableCellAlign? align = null)
    {
        return new TableColumn<TRow>(header, (cell, row) =>
        {
            var ideo = getIdeo(row);
            if (ideo == null)
                cell.Text("-", Box().TextColor(ColoredText.SubtleGrayColor));
            else
                cell.Icon(ideo.Icon, ideo.Color);
        })
        {
            Width = width ?? TableColumnWidth.Fixed(120f),
            Align = align ?? TableCellAlign.Center,
            OnCellHover = (r, row) =>
            {
                if (getIdeo(row) is not { } ideo) return;
                TooltipHandler.ClearTooltipsFrom(r);
                TooltipHandler.TipRegion(r, IdeoTooltip(ideo));
            },
            Sort = TableColumn<TRow>.ByText(row => getIdeo(row)?.name ?? "",
                StringComparison.CurrentCultureIgnoreCase)
        };
    }

    /// <summary>The "View" button that opens what <paramref name="getTarget" /> returns, at the end of a row.</summary>
    public static TableColumn<TRow> ViewButton<TRow>(IEditorContext ctx, Func<TRow, object> getTarget)
    {
        return new TableColumn<TRow>("", (cell, row) => cell.Button("View", variant: ComponentVariant.Soft,
            size: ComponentSize.Small, onClick: _ => ctx.Navigate(getTarget(row)), id: "view"))
        {
            Width = TableColumnWidth.Fixed(64f)
        };
    }

    /// <summary>The "i" of the health tab: opens vanilla's info card, which <paramref name="getCard" /> makes.</summary>
    public static TableColumn<TRow> InfoButton<TRow>(Func<TRow, Dialog_InfoCard> getCard)
    {
        return new TableColumn<TRow>("", (cell, row) => cell.Button(icon: TexButton.Info,
            variant: ComponentVariant.Ghost, size: ComponentSize.Small,
            onClick: _ => Find.WindowStack.Add(getCard(row)),
            onHover: r => TooltipHandler.TipRegion(r, "DefInfoTip".Translate()), id: "info"))
        {
            Width = TableColumnWidth.Fixed(24f)
        };
    }

    /// <summary>A "×" button that calls <paramref name="onDelete" /> for the row, with an optional tooltip.</summary>
    public static TableColumn<TRow> DeleteButton<TRow>(Action<TRow> onDelete, string? tooltip = null)
    {
        return new TableColumn<TRow>("", (cell, row) => cell.Button("×", variant: ComponentVariant.Ghost,
            size: ComponentSize.Small, onClick: _ => onDelete(row), id: "delete",
            onHover: tooltip == null ? null : r => TooltipHandler.TipRegion(r, tooltip)))
        {
            Width = TableColumnWidth.Fixed(36f)
        };
    }

    /// <summary>
    ///     The name of the mod a def comes from, in grey. Takes the def from the row, so rows that only hold a def
    ///     (a trait record) can use it too. Fixed at 150px unless told otherwise.
    /// </summary>
    public static TableColumn<TRow> Source<TRow>(Func<TRow, Def?> getDef, TableColumnWidth? width = null)
    {
        return TableColumn<TRow>.Text("Source", row => getDef(row)?.modContentPack?.Name ?? "",
            width ?? TableColumnWidth.Fixed(150f), ColoredText.SubtleGrayColor, sortable: true);
    }

    /// <summary>A def's label (its defName when it has none) in a table of defs, sorted by it.</summary>
    public static TableColumn<TDef> DefLabel<TDef>(string header, TableColumnWidth? width = null) where TDef : Def
    {
        return TableColumn<TDef>.Text(header, def => CrumbInfo.Label(def), width,
            comparison: StringComparison.CurrentCultureIgnoreCase, sortable: true);
    }

    /// <summary>A small icon drawn from a texture, tinted when <paramref name="getColor" /> is given.</summary>
    public static TableColumn<TRow> Icon<TRow>(Func<TRow, Texture?> getIcon, Func<TRow, Color>? getColor = null,
        float width = 28f, ComponentSize size = ComponentSize.Default)
    {
        return new TableColumn<TRow>("", (cell, row) =>
        {
            if (getIcon(row) is { } icon) cell.Icon(icon, getColor?.Invoke(row), size);
        })
        {
            Width = TableColumnWidth.Fixed(width)
        };
    }

    /// <summary>A small icon the caller draws into its rect, for icons that are more than a texture.</summary>
    public static TableColumn<TRow> DrawnIcon<TRow>(Action<Rect, TRow> draw, float width = 36f)
    {
        return new TableColumn<TRow>("", (cell, row) => cell.Div(draw: r => draw(r, row),
            style: Box().Size(GenUI.SmallIconSize, GenUI.SmallIconSize).Shrink(0f)))
        {
            Width = TableColumnWidth.Fixed(width)
        };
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
}
