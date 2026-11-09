using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     Picks the pawn's hair from a table: click a row to set it, the pawn's own hair is highlighted, hovering a row
///     previews the hair in the pawn's hair colour, the headers sort and the search box filters on the label.
/// </summary>
public class PawnSection_Hair() : SectionWorker<Pawn>("Hair", SectionCategory.Appearance)
{
    private const float RowHeight = 30f;
    private const int RowsVisible = 10;
    private string _query = "";

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null, style: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            b2.Table(DefDatabase<HairDef>.AllDefsListForReading, GetColumns(t), RowHeight, RowsVisible,
                def => def.defName,
                def => t.story.hairDef == def,
                def => AppearanceUtility.TrySetHairFor(def, t),
                (r, def) => UIUtility.DefIconPreview(r, def, t.story.HairColor),
                sortable: true,
                searchText: def => def.LabelCap,
                filter: _query, style: Box().Height(RowHeight * RowsVisible));

            b2.Div(b3 =>
            {
                b3.Button("Browse...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => OpenGrid(t, ctx));
                b3.Input(_query, v => _query = v, placeholder: "Search",
                    style: Box().Width(180f).MarginLeft(Dimension.Auto()));
            }, style: Row(GenUI.GapTiny).WidthFull());
        }, style: Column(GenUI.GapTiny));
    }

    /// <summary>
    ///     A grid of every hair: clicking one puts it on the pawn right away so the preview shows it, Apply keeps it
    ///     and closing the window any other way puts the original hair back.
    /// </summary>
    private static void OpenGrid(Pawn pawn, IEditorContext ctx)
    {
        var original = pawn.story.hairDef;

        Find.WindowStack.Add(new Window_Grid<HairDef>(
            DefDatabase<HairDef>.AllDefsListForReading,
            (r, h) =>
            {
                using (new GUIColor(pawn.story.HairColor)) Widgets.DefIcon(r, h);
            },
            ctx.Window,
            title: "Hair",
            searchText: h => h.LabelCap,
            current: () => original,
            detailsSlot: (b, current, selected) =>
            {
                b.Div(b2 =>
                {
                    b2.PawnPortrait(pawn, cameraOffset: new Vector3(0f, 0f, 0.35f), zoom: 2f, renderHeadgear: false,
                        style: Box().Height(128f));
                    b2.PawnPortrait(pawn, rot: Rot4.East, cameraOffset: new Vector3(0f, 0f, 0.35f), zoom: 2f,
                        renderHeadgear: false,
                        style: Box().Height(128f));
                    b2.PawnPortrait(pawn, rot: Rot4.North, cameraOffset: new Vector3(0f, 0f, 0.35f), zoom: 2f,
                        renderHeadgear: false,
                        style: Box().Height(128f));
                }, style: Row().JustifyAround().WidthFull().MarginTop(GenUI.GapSmall));


                b.Div(labels =>
                {
                    labels.Text($"Current: {current?.LabelCap ?? "None"}".Colorize(ColoredText.SubtleGrayColor));
                    labels.Text($"New: {selected?.LabelCap ?? "None".Colorize(ColoredText.SubtleGrayColor)}");
                }, style: Column().SelfEnd().Width(200f).MarginTop(GenUI.GapSmall));
            },
            onRowHover: (r, h) => TooltipHandler.TipRegion(r, h.LabelCap),
            onPreview: h => AppearanceUtility.TrySetHairFor(h, pawn),
            onRevert: () => AppearanceUtility.TrySetHairFor(original, pawn)));
    }

    // Built every frame: the icon column needs this pawn's hair colour.
    private static IReadOnlyList<TableColumn<HairDef>> GetColumns(Pawn pawn)
    {
        return
        [
            new TableColumn<HairDef>("", (cell, def) =>
            {
                if (def.Icon != null) cell.Icon(def.Icon, pawn.story.HairColor, ComponentSize.Large);
            }) { Width = TableColumnWidth.Fixed(36f) },
            TableColumn<HairDef>.Text("Label", def => def.LabelCap, TableColumnWidth.Fill(3f),
                comparison: StringComparison.CurrentCultureIgnoreCase),
            new TableColumn<HairDef>("Gender", (cell, def) => cell.Icon(GenderIcon(def)))
            {
                Width = TableColumnWidth.Fixed(80f),
                Sort = TableColumn<HairDef>.By(def => GenderOrder(def))
            },
            TableColumn<HairDef>.Text("Style", def => def.StyleItemCategory?.LabelCap ?? ""),
            TableColumn<HairDef>.Text("Source", def => def.modContentPack?.Name ?? "",
                color: ColoredText.SubtleGrayColor)
        ];
    }

    private static int GenderOrder(HairDef def)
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

    private static Texture2D GenderIcon(HairDef def)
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