using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.ComponentTable;
using static Void.Styles;

namespace Providence;

/// <summary>
///     What a <see cref="Hediff_Cheat" /> does: a table of stats and one of capacities, each row with what is added,
///     what it is multiplied by and the value the pawn has with it. An edit goes through <see cref="DeathGuard" />.
///     <para>
///         The inputs hold whole numbers: a factor and the offset of a plain number are hundredths shown as decimals,
///         and the offset of a percentage is in percent.
///     </para>
/// </summary>
public class HediffSection_Cheat() : HediffSection("Tweaks")
{
    private const int Limit = 10_000_000;

    private static readonly Style Subtle = Box().NoWrap().TextColor(ColoredText.SubtleGrayColor);
    private static readonly Style NameStyle = Box().NoWrap().MinW(0f);
    private static readonly Style InputStyle = Box().W(76f);

    protected override bool Applies(Hediff h)
    {
        return h is Hediff_Cheat;
    }

    protected override void DrawSectionContents(UIBranch b, Hediff h, IEditorContext ctx)
    {
        var cheat = (Hediff_Cheat)h;
        b.Div(b2 =>
        {
            b2.Table([.. cheat.Stats], StatColumns(cheat), rowKey: t => t.stat.defName, emptyText: "No stat offsets");
            b2.Button("Add stat", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenStats(cheat, ctx)).SelfStart();

            b2.Table([.. cheat.Capacities], CapacityColumns(cheat), rowKey: t => t.capacity.defName,
                id: "capacities", emptyText: "No capacity offsets");
            b2.Button("Add capacity", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenCapacities(cheat)).SelfStart();
        }).Column(GenUI.GapSmall).WFull();
    }

    private static IReadOnlyList<TableColumn<Hediff_Cheat.StatTweak>> StatColumns(Hediff_Cheat cheat)
    {
        return
        [
            new TableColumn<Hediff_Cheat.StatTweak>("Stat", (cell, t) => cell.Text(t.stat.LabelCap, NameStyle)
                    .Tooltip(() => t.stat.description))
                { Width = TableColumnWidth.Fill(2f), Align = TableCellAlign.Start },
            new TableColumn<Hediff_Cheat.StatTweak>("Offset", (cell, t) =>
                {
                    var percent = IsPercent(t.stat);
                    Number(cell, t.offset, v => Edit(cheat, () => t.offset, x => t.offset = x, v,
                        t.stat.LabelCap), percent);
                    if (percent) cell.Text("%", Subtle);
                })
                { Width = TableColumnWidth.Fixed(160f), Align = TableCellAlign.Start },
            new TableColumn<Hediff_Cheat.StatTweak>("Factor", (cell, t) => Number(cell, t.factor,
                    v => Edit(cheat, () => t.factor, x => t.factor = x, v, t.stat.LabelCap), false, 0f))
                { Width = TableColumnWidth.Fixed(160f), Align = TableCellAlign.Start },
            new TableColumn<Hediff_Cheat.StatTweak>("Value", (cell, t) => DrawValue(cell, cheat.pawn, t.stat))
                { Width = TableColumnWidth.Fixed(80f), Align = TableCellAlign.Start },
            TableColumns.DeleteButton<Hediff_Cheat.StatTweak>(t =>
                Remove(cheat, cheat.Stats, t, t.stat.LabelCap))
        ];
    }

    private static IReadOnlyList<TableColumn<Hediff_Cheat.CapacityTweak>> CapacityColumns(Hediff_Cheat cheat)
    {
        return
        [
            new TableColumn<Hediff_Cheat.CapacityTweak>("Capacity",
                    (cell, t) => cell.Text(CapacityLabel(cheat.pawn, t.capacity), NameStyle))
                { Width = TableColumnWidth.Fill(2f), Align = TableCellAlign.Start },
            new TableColumn<Hediff_Cheat.CapacityTweak>("Offset", (cell, t) =>
                {
                    Number(cell, t.offset, v => Edit(cheat, () => t.offset, x => t.offset = x, v,
                        CapacityLabel(cheat.pawn, t.capacity)), true);
                    cell.Text("%", Subtle);
                })
                { Width = TableColumnWidth.Fixed(160f), Align = TableCellAlign.Start },
            new TableColumn<Hediff_Cheat.CapacityTweak>("Factor", (cell, t) => Number(cell, t.factor,
                    v => Edit(cheat, () => t.factor, x => t.factor = x, v,
                        CapacityLabel(cheat.pawn, t.capacity)), false, 0f))
                { Width = TableColumnWidth.Fixed(160f), Align = TableCellAlign.Start },
            /*
             new TableColumn<Hediff_Cheat.CapacityTweak>("Limit", (cell, t) =>
                {
                    cell.Checkbox(t.limited, on => Edit(cheat, () => t.limited, x => t.limited = x, on,
                        CapacityLabel(cheat.pawn, t.capacity)), size: ComponentSize.Small, id: "limited");
                    Number(cell, t.max, v => Edit(cheat, () => t.max, x => t.max = x, v,
                        CapacityLabel(cheat.pawn, t.capacity)), true, "max", 0f, disabled: t.limited);
                    cell.Text("%", Subtle);
                })
                { Width = TableColumnWidth.Fixed(150f), Align = TableCellAlign.Start },
                */
            new TableColumn<Hediff_Cheat.CapacityTweak>("Value", (cell, t) => cell.Text(
                    cheat.pawn.health.capacities.GetLevel(t.capacity).ToStringPercent(), Subtle))
                { Width = TableColumnWidth.Fixed(80f), Align = TableCellAlign.Start },
            TableColumns.DeleteButton<Hediff_Cheat.CapacityTweak>(t =>
                Remove(cheat, cheat.Capacities, t, CapacityLabel(cheat.pawn, t.capacity)))
        ];
    }

    /// <summary>A percentage is typed as percent, the rest as a decimal with two places.</summary>
    private static void Number(UIBranch cell, float value, Action<float> set, bool percent,
        float? min = null, bool disabled = false)
    {
        cell.InputNumber(Mathf.RoundToInt(value * 100f), v => set(v / 100f),
            min == null ? -Limit : Mathf.RoundToInt(min.Value * 100f), Limit, percent ? 1 : 10,
            size: ComponentSize.Small, style: InputStyle, decimals: percent ? 0 : 2, disabled: disabled);
    }

    private static void DrawValue(UIBranch cell, Pawn pawn, StatDef stat)
    {
        // Asking for a disabled stat logs an error.
        if (stat.Worker.IsDisabledFor(pawn))
        {
            cell.Text("-", Subtle);
            return;
        }

        var value = pawn.GetStatValue(stat);
        cell.Text(stat.ValueToString(value), Subtle).Tooltip(() =>
            stat.Worker.GetExplanationFull(StatRequest.For(pawn), stat.toStringNumberSense, value));
    }

    private static bool IsPercent(StatDef stat)
    {
        return stat.toStringStyle is ToStringStyle.PercentZero or ToStringStyle.PercentOne
            or ToStringStyle.PercentTwo;
    }

    private static string CapacityLabel(Pawn pawn, PawnCapacityDef capacity)
    {
        return capacity.GetLabelFor(pawn).CapitalizeFirst();
    }

    /// <summary>Sets one value of a tweak, asking first if it would kill the pawn.</summary>
    private static void Edit<T>(Hediff_Cheat cheat, Func<T> get, Action<T> set, T value, string what)
    {
        var old = get();

        DeathGuard.Confirm(cheat.pawn, () => DeathGuard.CauseIf(cheat.pawn, () =>
            {
                set(value);
                cheat.Rebuild();
            }, () =>
            {
                set(old);
                cheat.Rebuild();
            }), Apply, $"Changing {what}");
        return;

        void Apply()
        {
            set(value);
            cheat.Changed();
        }
    }

    // Taking a tweak away can kill too: it may be what keeps the pawn alive.
    private static void Remove<T>(Hediff_Cheat cheat, List<T> tweaks, T tweak, string what)
    {
        var index = tweaks.IndexOf(tweak);
        if (index < 0) return;

        DeathGuard.Confirm(cheat.pawn, () => DeathGuard.CauseIf(cheat.pawn, () =>
            {
                tweaks.RemoveAt(index);
                cheat.Rebuild();
            }, () =>
            {
                tweaks.Insert(index, tweak);
                cheat.Rebuild();
            }), () =>
            {
                tweaks.Remove(tweak);
                cheat.Changed();
            }, $"Removing the change to {what}");
    }

    private static void OpenStats(Hediff_Cheat cheat, IEditorContext ctx)
    {
        var request = StatRequest.For(cheat.pawn);

        bool Has(StatDef stat)
        {
            return cheat.Stats.Any(t => t.stat == stat);
        }

        Find.WindowStack.Add(new Window_Table<StatDef>(
            [.. DefDatabase<StatDef>.AllDefs.OrderBy(def => def.label)],
            [
                TableColumns.DefLabel<StatDef>("Stat", TableColumnWidth.Fill(3f)),
                TableColumn<StatDef>.Text("Category", def => def.category?.LabelCap ?? "", TableColumnWidth.Fixed(140f),
                    ColoredText.SubtleGrayColor, sortable: true),
                TableColumns.Source<StatDef>(def => def)
            ],
            ctx.Window,
            "Add stat",
            [
                new RowFilter_DefContentSource<StatDef>(),
                new RowFilter_Property<StatDef>("Category", def => def.category?.LabelCap),
                new RowFilter_Toggle<StatDef>("On this pawn", def => def.Worker.ShouldShowFor(request),
                    "Only the stats the pawn's info card shows. The rest may do nothing for a pawn.", true)
            ],
            CrumbInfo.Label,
            rowTooltip: def => def.description,
            onApply: def =>
            {
                // A tweak that changes nothing yet, so nothing to ask about.
                if (!Has(def)) cheat.Stats.Add(new Hediff_Cheat.StatTweak(def));
                cheat.Changed();
            },
            isOwned: Has));
    }

    private static void OpenCapacities(Hediff_Cheat cheat)
    {
        Find.WindowStack.Add(new FloatMenu([
            .. DefDatabase<PawnCapacityDef>.AllDefs.OrderBy(def => def.listOrder).Select(def =>
                new FloatMenuOption(CapacityLabel(cheat.pawn, def), cheat.Capacities.Any(t => t.capacity == def)
                    ? null
                    : () =>
                    {
                        cheat.Capacities.Add(new Hediff_Cheat.CapacityTweak(def));
                        cheat.Changed();
                    }))
        ]));
    }
}