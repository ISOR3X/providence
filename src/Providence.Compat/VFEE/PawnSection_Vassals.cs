using Providence.Components;
using RimWorld;
using Verse;
using VFEEmpire;
using Void;
using Void.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence.Compat.VFEE;

/// <summary>
///     The vassals of a pawn, with a quick way to give them some and take them away, whatever their title and vassalage
///     points allow. Goes at the bottom of the pawn's tab, under a heading of its own.
/// </summary>
[RequiresMod("OskarPotocki.VFE.Empire")]
public class PawnSection_Vassals() : SlottedSectionWorker<Pawn>("Vassals")
{
    protected override Slot AttachTo => TabWorker.Of<PawnTab_General>().Bottom;

    public override int Order => 110;

    public override bool ShowFor(object obj)
    {
        // Without a game there are no settlements.
        return obj is Pawn { royalty: not null } && Current.Game?.World != null;
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        var component = WorldComponent_Vassals.Instance;
        var vassals = component.AllVassalsOf(pawn).ToList();

        b.Heading(Label);
        if (vassals.Count == 0)
            b.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
        else
            b.Table(vassals, Columns(), RowHeight, v => v.Settlement.ID.ToString(), rowTooltip: v =>
                {
                    var text = v.Type.description;
                    var amount = v.Type.Worker.AmountProducedRange(v);
                    text += "\n";
                    if (v.Setting.IsSpecial())
                        text += "VFEE.CreatedSpecial".Translate(IntRangeToString(amount),
                            v.Type.ResourceLabelCap(amount.max), v.Type.deliveryDays ?? -1);
                    else
                    {
                        text += "VFEE.Created".Translate(IntRangeToString(amount), v.Type.ResourceLabelCap(amount.max));
                    }

                    return text;
                },
                style: TableMaxRows(RowsVisible, RowHeight));

        b.Div(row =>
        {
            row.Button("Add vassal...", size: ComponentSize.Small, onClick: _ => OpenMenu(component, pawn));
            // row.Button("Add 5", size: ComponentSize.Small, onClick: _ =>
            // {
            //     foreach (var info in Free(component).Take(5).ToList()) Assign(info, pawn);
            // });
            row.Button("Release all", size: ComponentSize.Small,
                onClick: _ => component.ReleaseAllVassalsOf(pawn));
        }, style: Row(GenUI.GapTiny).SelfStart());
        return;

        // Copy of VanillaFactionsExpanded-Empire\1.7\Source\VFEEmpire\VFEEmpire\UI\RoyaltyTabWorker_Vassals.cs
        static string IntRangeToString(IntRange range) =>
            range.min == range.max ? range.min.ToString() : $"{range.min} to {range.max}";
    }

    private const float RowHeight = 30f;
    private const int RowsVisible = 6;

    private static IReadOnlyList<TableColumn<TitheInfo>> Columns()
    {
        // TODO: Trigger delivery column
        return
        [
            new TableColumn<TitheInfo>("", (cell, v) => cell.Icon(v.Type.Icon, size: ComponentSize.Large))
            {
                Width = TableColumnWidth.Fixed(36f),
                Align = TableCellAlign.Center
            },
            TableColumn<TitheInfo>.Text("Label", v => v.Settlement.Name, TableColumnWidth.Fill(2f), sortable: true),
            TableColumn<TitheInfo>.Text("Type", v => v.Type.LabelCap.ToString().Colorize(ColoredText.SubtleGrayColor), TableColumnWidth.Fill(1f),
                sortable: true),
            new TableColumn<TitheInfo>("Next delivery", (cell, v) => cell.Text(NextDelivery(v)))
            {
                Width = TableColumnWidth.Fixed(110f),
                Align = TableCellAlign.Center,
                Sort = (a, b) => DaysLeft(a).CompareTo(DaysLeft(b))
            },
            TableColumns.DeleteButton<TitheInfo>(Release, "Releases the vassal.")
        ];
    }

    private static int DaysLeft(TitheInfo v)
    {
        return v.Setting.IsDisabled() ? int.MaxValue : v.Setting.DeliveryDays(v) - v.DaysSinceDelivery;
    }

    private static string NextDelivery(TitheInfo v)
    {
        return v.Setting.IsDisabled() ? "-" : $"{Math.Max(0, DaysLeft(v))} days";
    }

    private static IEnumerable<TitheInfo> Free(WorldComponent_Vassals component)
    {
        return component.AllPossibleVassals.Where(info => info.Lord == null);
    }

    private static void OpenMenu(WorldComponent_Vassals component, Pawn pawn)
    {
        var options = Free(component)
            .Select(info => new FloatMenuOption($"{info.Settlement.Name} ({info.Type.LabelCap})",
                () => Assign(info, pawn)))
            .ToList();
        if (options.Count == 0) options.Add(new FloatMenuOption("No Empire settlement is free", null));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    // As their window does it.
    private static void Assign(TitheInfo info, Pawn pawn)
    {
        info.Lord = pawn;
        info.DaysSinceDelivery = 0;
        info.Setting = info.Setting.IsSpecial() ? TitheSetting.Special : TitheSetting.EveryWeek;
    }

    private static void Release(TitheInfo info)
    {
        info.Lord = null;
        info.DaysSinceDelivery = 0;
        info.Setting = info.Setting.IsSpecial() ? TitheSetting.Special : TitheSetting.Never;
    }
}