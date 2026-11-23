using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

/// <summary>
///     Picks one of a pawn's style items (hair, beard, tattoos) from a table: click a row to set it, the pawn's own is
///     highlighted, hovering a row previews the icon, the headers sort and the search box filters on the label. Browse
///     opens a grid with filters, a live preview and Apply; closing it any other way puts the original back.
/// </summary>
public abstract class PawnSection_StyleItem<T>(string label) : SectionWorker<Pawn>(label, SectionCategory.Appearance)
    where T : StyleItemDef
{
    private const float RowHeight = 30f;
    private const int RowsVisible = 10;

    // A fixed size, so the table does not change height as the search narrows its rows.
    private static readonly Style TableStyle = Box().Height(TableHeight(RowsVisible, RowHeight));

    private List<T>? _items;
    private string _query = "";
    private readonly TextFilter<T> _filter = new(def => def.LabelCap);

    /// <summary>Everything that can be picked; built once, since the table keeps its sorting for the same list.</summary>
    protected abstract List<T> AllItems();

    protected abstract T Current(Pawn pawn);

    protected abstract void Set(T item, Pawn pawn);

    /// <summary>What the icons are tinted with.</summary>
    protected virtual Color IconColor(Pawn pawn)
    {
        return pawn.story.HairColor;
    }

    /// <summary>Where the preview portraits look: the head by default.</summary>
    protected virtual Vector3 PortraitOffset => new(0f, 0f, 0.35f);

    protected virtual float PortraitZoom => 2f;

    protected virtual bool PortraitShowsClothes => false;

    /// <summary>
    ///     Why the pawn cannot have this at all, if so. The section then says so in place of the table, which is better
    ///     than a section that is there for some pawns and not for others.
    /// </summary>
    protected virtual string? UnavailableReason(Pawn pawn)
    {
        return null;
    }

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null, style: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var items = _items ??= AllItems();

        if (UnavailableReason(t) is { } reason)
        {
            b.Div(b2 =>
            {
                b2.Text(reason, Box().TextColor(ColoredText.SubtleGrayColor));
            }, style: Column().WidthFull().HeightFull().ItemsCenter().JustifyCenter());
            return;
        }

        b.Div(b2 =>
        {
            b2.Table(_filter.Get(items, _query), GetColumns(t), RowHeight, def => def.defName,
                drawRow: (r, def) =>
                {
                    if (Current(t) == def) Widgets.DrawHighlightSelected(r);
                },
                onRowClick: def => Set(def, t),
                onRowHover: (r, def) => UIUtility.DefIconPreview(r, def, IconColor(t)),
                style: TableStyle);

            b2.Div(b3 =>
            {
                b3.Button("Browse...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => OpenGrid(items, t, ctx));
                b3.Input(_query, v => _query = v, placeholder: "Search",
                    style: Box().Width(180f).MarginLeft(Dimension.Auto()), size: ComponentSize.Small);
            }, style: Row(GenUI.GapTiny).WidthFull());
        }, style: Column(GenUI.GapTiny));
    }

    private void OpenGrid(List<T> items, Pawn pawn, IEditorContext ctx)
    {
        var original = Current(pawn);

        Find.WindowStack.Add(new Window_Grid<T>(
            items,
            (r, def) =>
            {
                using (new GUIColor(IconColor(pawn)))
                {
                    Widgets.DefIcon(r, def);
                }
            },
            ctx.Window,
            Label,
            filters:
            [
                new RowFilter_Property<T>("Gender", d => d.styleGender.ToString().ReadableCamelCase()),
                new RowFilter_Property<T>("Style", d => d.StyleItemCategory.LabelCap.ToString()),
                new RowFilter_DefContentSource<T>()
            ],
            searchText: d => d.LabelCap,
            current: () => original,
            detailsSlot: (b, _, _) => b.Div(b2 =>
            {
                foreach (var rot in (Rot4[])[Rot4.South, Rot4.East, Rot4.North])
                    b2.PawnPortrait(pawn, rot, PortraitOffset, PortraitZoom, false, PortraitShowsClothes,
                        Box().Height(128f), id: "portrait" + rot.AsInt);
            }, style: Row().JustifyAround().WidthFull().MarginTop(GenUI.GapSmall)),
            onRowHover: (r, d) => TooltipHandler.TipRegion(r, d.LabelCap),
            onPreview: d => Set(d, pawn),
            onRevert: () => Set(original, pawn)));
    }

    // Built every frame: the icon column needs this pawn's color.
    private IReadOnlyList<TableColumn<T>> GetColumns(Pawn pawn)
    {
        return
        [
            TableColumns.Icon<T>(def => def.Icon, _ => IconColor(pawn), 36f, ComponentSize.Large),
            TableColumn<T>.Text("Label", def => def.LabelCap, TableColumnWidth.Fill(3f),
                comparison: StringComparison.CurrentCultureIgnoreCase, align: TableCellAlign.Start, sortable: true),
            new TableColumn<T>("Gender", (cell, def) => cell.Icon(GenderIcon(def)))
            {
                Width = TableColumnWidth.Fill(1f),
                SortKey = def => GenderOrder(def),
                Align = TableCellAlign.Center
            },
            TableColumn<T>.Text("Style", def => def.StyleItemCategory?.LabelCap ?? "", sortable: true),
            TableColumns.Source<T>(def => def, TableColumnWidth.Fill())
        ];
    }

    private static int GenderOrder(StyleItemDef def)
    {
        return def.styleGender switch
        {
            StyleGender.Male => 0,
            StyleGender.MaleUsually => 1,
            StyleGender.Any => 2,
            StyleGender.FemaleUsually => 3,
            StyleGender.Female => 4,
            _ => 2
        };
    }

    private static Texture2D GenderIcon(StyleItemDef def)
    {
        return def.styleGender switch
        {
            StyleGender.MaleUsually => ProvidenceTex.MaleUsually,
            StyleGender.Male => Gender.Male.GetIcon(),
            StyleGender.FemaleUsually => ProvidenceTex.FemaleUsually,
            StyleGender.Female => Gender.Female.GetIcon(),
            _ => Gender.None.GetIcon()
        };
    }
}
