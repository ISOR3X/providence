using Providence;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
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

    public override bool ShowFor(object obj) =>
        obj is Pawn { story: not null, style: not null } p && p.kindDef.RaceProps.Humanlike;

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(root =>
        {
            root.Table(DefDatabase<HairDef>.AllDefsListForReading, GetColumns(t), RowHeight, RowsVisible,
                rowKey: def => def.defName,
                highlightRow: def => t.story.hairDef == def,
                onRowClick: def => AppearanceUtility.TrySetHairFor(def, t),
                onRowHover: (r, def) => UIUtility.DefIconPreview(r, def, t.story.HairColor),
                sortable: true,
                searchText: def => def.LabelCap,
                filter: _query, style: Box().Height(RowHeight * RowsVisible));

            root.Input(_query, v => _query = v, placeholder: "Search", style: Box().Width(180f).SelfEnd());
        }, style: Column(GenUI.GapTiny));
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
