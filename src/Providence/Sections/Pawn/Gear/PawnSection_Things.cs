using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     A pawn's things in a table: icon, label, material, quality and mass, and a View button that navigates to the
///     thing. An Add button under the table opens a table of what can be given to the pawn.
/// </summary>
public abstract class PawnSection_Things(string label, string addLabel)
    : SectionWorker<Pawn>(label, SectionCategory.Gear)
{
    private const float RowHeight = 28f;
    private const int RowsVisible = 8;

    // The selected thing is only remembered (weakly), and counts as nothing selected once it is not in the pawn's list.
    // Each of the three sections (inventory, equipment, apparel) is its own instance, so has its own.
    private System.WeakReference<Thing>? _selected;

    protected abstract IEnumerable<Thing> Things(Pawn pawn);

    protected abstract void OpenAdd(Pawn pawn, IEditorContext ctx);

    /// <summary>Takes the thing out of the pawn and destroys it, the way the pawn's own tracker does.</summary>
    protected abstract void Delete(Pawn pawn, Thing thing);

    public override bool ShowFor(object obj)
    {
        return obj is Pawn p && p.kindDef.RaceProps.Humanlike;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        // A new list each frame, so the table is not sortable: it would forget its order at every one of them.
        var things = Things(t).ToList();
        var selected = _selected != null && _selected.TryGetTarget(out var s) && things.Contains(s) ? s : null;

        b.Div(b2 =>
        {
            if (things.Count == 0) b2.Text("None", Box().TextColor(ColoredText.SubtleGrayColor));
            else
                b2.Table(things, GetColumns(t, ctx), RowHeight, RowsVisible, thing => thing.ThingID,
                    highlightRow: thing => thing == selected,
                    sortable: true,
                    onRowClick: thing => _selected = thing == selected ? null : new System.WeakReference<Thing>(thing),
                    onRowHover: (r, thing) => TooltipHandler.TipRegion(r, thing.GetTooltip()));

            b2.Div(b3 =>
            {
                b3.Button(addLabel, variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => OpenAdd(t, ctx));
                var damaged = things.Any(thing => thing.def.useHitPoints && thing.HitPoints < thing.MaxHitPoints);
                b3.Button("Repair all", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => RepairAll(things), disabled: !damaged, id: "repair",
                    onHover: r => TooltipHandler.TipRegion(r, "Sets the hit points of every item to its maximum."));
                DrawActions(b3, t, things, ctx);
            }, style: Row(GenUI.GapTiny));
        }, style: Column(GenUI.GapSmall));
    }

    /// <summary>
    ///     Columns this kind of gear has on top of the shared ones: they come after Color, before the info and View
    ///     buttons. A cell is drawn for every row, so it checks what it applies to (and draws nothing if it does not).
    /// </summary>
    protected virtual IEnumerable<TableColumn<Thing>> ExtraColumns(IEditorContext ctx)
    {
        return [];
    }

    /// <summary>
    ///     Buttons this kind of gear has on top of Add and Repair all, drawn after them in the same row. A button needs an
    ///     id of its own when several are drawn from one line.
    /// </summary>
    protected virtual void DrawActions(UIBranch b, Pawn pawn, List<Thing> things, IEditorContext ctx)
    {
    }

    private static void RepairAll(IEnumerable<Thing> things)
    {
        foreach (var thing in things)
            if (thing.def.useHitPoints)
                thing.HitPoints = thing.MaxHitPoints;
    }

    /// <summary>Asks before something that destroys items, which cannot be undone.</summary>
    protected static void Confirm(string text, Action action)
    {
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(text, action, true));
    }

    private IReadOnlyList<TableColumn<Thing>> GetColumns(Pawn pawn, IEditorContext ctx)
    {
        return
        [
            new TableColumn<Thing>("", (cell, thing) => cell.Div(draw: r => Widgets.ThingIcon(r, thing),
                    style: Box().Size(GenUI.SmallIconSize, GenUI.SmallIconSize).Shrink(0f)))
                { Width = TableColumnWidth.Fixed(36f) },
            TableColumn<Thing>.Text("Label", thing => thing.LabelCap, TableColumnWidth.Fill(4f),
                align: TableCellAlign.Start),
            new TableColumn<Thing>("Material", (b, t) =>
            {
                if (t.Stuff != null)
                    b.Button(t.Stuff.LabelCap, t.Stuff.uiIcon, size: ComponentSize.Small,
                        onClick: _ => ThingSection_Material.OpenStuffChangeMenuFor(t));
                else
                    b.Text("-".Colorize(ColoredText.SubtleGrayColor));
            })
            {
                Width = TableColumnWidth.Fill(3f), Sort = TableColumn<Thing>.ByText(t => t.Stuff?.LabelCap ?? ""),
                Align = TableCellAlign.Start
            },
            new TableColumn<Thing>("Quality", (b, t) =>
            {
                if (t.TryGetQuality(out var q))
                    b.Button(q.GetLabel().CapitalizeFirst(), size: ComponentSize.Small,
                        onClick: _ => ThingSection_Quality.OpenQualityChangeMenuFor(t));
                else
                    b.Text("-".Colorize(ColoredText.SubtleGrayColor));
            })
            {
                Width = TableColumnWidth.Fill(1.5f),
                Sort =
                    TableColumn<Thing>.ByText(t => t.TryGetQuality(out var q) ? q.GetLabel().CapitalizeFirst() : ""),
                Align = TableCellAlign.Start
            },
            new TableColumn<Thing>("Color", (b, t) =>
            {
                if (t.HasComp<CompColorable>())
                    b.ColorSwatch(t.DrawColor, onClick: _ => ThingSection_Color.OpenThingColorPickerFor(t, ctx));
            })
            {
                Width = TableColumnWidth.Fixed(60f),
                Align = TableCellAlign.Center,
            },
            .. ExtraColumns(ctx),
            new TableColumn<Thing>("", (cell, thing) => cell.Button("View", variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, onClick: _ => ctx.Navigate(thing), id: "view"))
                { Width = TableColumnWidth.Fixed(64f) },
            new TableColumn<Thing>("", (cell, h) => cell.Button(icon: TexButton.Info, variant: ComponentVariant.Ghost,
                    size: ComponentSize.Small, onClick: _ => Find.WindowStack.Add(new Dialog_InfoCard(h)),
                    onHover: r => TooltipHandler.TipRegion(r, "DefInfoTip".Translate()), id: "info"))
                { Width = TableColumnWidth.Fixed(24f) },
            new TableColumn<Thing>("", (cell, h) => cell.Button("×", variant: ComponentVariant.Ghost,
                    size: ComponentSize.Small, onClick: _ => Delete(pawn, h), id: "delete",
                    onHover: r => TooltipHandler.TipRegion(r, "Destroys the item.")))
                { Width = TableColumnWidth.Fixed(36f) },
            // TableColumn<Thing>.Text("Quality",
            //     thing => thing.TryGetQuality(out var q) ? q.GetLabel().CapitalizeFirst() : "-",
            //     TableColumnWidth.Fill(1f), ColoredText.SubtleGrayColor),
            // TableColumn<Thing>.Text("Mass", thing => (thing.GetStatValue(StatDefOf.Mass) * thing.stackCount)
            //     .ToStringMass(), TableColumnWidth.Fill(1f), ColoredText.SubtleGrayColor),
        ];
    }
}