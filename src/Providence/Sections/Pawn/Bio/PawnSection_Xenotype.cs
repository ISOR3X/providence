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
