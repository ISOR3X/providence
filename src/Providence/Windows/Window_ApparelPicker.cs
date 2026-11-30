using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Puts on, takes off and changes a pawn's apparel in one go: all the apparel the pawn can wear, under it what it
///     would wear (see <see cref="ApparelDraft" />), and under that the selected piece to edit. A click on an item
///     toggles it; a click on a piece in the second table selects it and scrolls to it in the first. Nothing happens to
///     the pawn until Apply.
/// </summary>
public class Window_ApparelPicker : OwnedWindow
{
    private const float FiltersWidth = 220f;
    private const float ApplyWidth = 120f;
    private const int DraftRows = 6;
    private const float StateAlpha = 0.2f;

    // Hangs above the issues button, which sits at the left, so it opens to the right of it.
    private static readonly Style IssuesStyle = Column(GenUI.GapTiny).Absolute()
        .InsetBottom(UIUtility.ButtonHeight + GenUI.GapTiny).InsetLeft(0f).Width(360f).MaxHeight(180f)
        .Padding(GenUI.GapTiny).OverflowYAuto();

    private static readonly Style IssueStyle = Box().WidthFull().Shrink(0f).Padding(2f);

    private readonly Pawn _pawn;
    private readonly IEditorContext _ctx;
    private readonly ApparelDraft _draft;

    private readonly IReadOnlyList<ThingDef> _defs;
    private readonly IReadOnlyList<ComponentTable.TableColumn<ThingDef>> _itemColumns;
    private readonly IReadOnlyList<ComponentTable.TableColumn<ApparelEntry>> _draftColumns;
    private readonly ComponentTable.TableHandle<ThingDef> _items = new();
    private readonly ComponentTable.TableHandle<ApparelEntry> _worn = new();

    private List<RowFilter<ThingDef>> _filters = [];
    private bool _filtersOpen;
    private string _query = "";
    private ApparelEntry? _selected;
    private bool _issuesOpen;
    private Rect _issuesButton;

    // New lists whenever what they hold changes: a table remembers its sorted rows for as long as it is given the
    // same list.
    private IReadOnlyList<ThingDef> _view = [];
    private IReadOnlyList<ApparelEntry> _draftView = [];
    private bool _viewDirty = true;
    private int _version = -1;

    public Window_ApparelPicker(Pawn pawn, IEditorContext ctx) : base(ctx.Window)
    {
        _pawn = pawn;
        _ctx = ctx;
        _draft = new ApparelDraft(pawn);
        // What is worn is listed whether or not it passes for something the pawn can put on.
        _defs =
        [
            .. DefDatabase<ThingDef>.AllDefs
                .Where(d => d.IsApparel && d.apparel.developmentalStageFilter.Has(pawn.DevelopmentalStage) &&
                            ApparelUtility.HasPartsToWear(pawn, d))
                .Union(pawn.apparel.WornApparel.Select(a => a.def))
                .OrderBy(d => d.label)
        ];

        _itemColumns =
        [
            TableColumns.DrawnIcon<ThingDef>(DrawItemIcon),
            TableColumns.DefLabel<ThingDef>("Label", ComponentTable.TableColumnWidth.Fill(3f)),
            ComponentTable.TableColumn<ThingDef>.Text("Tech level", TechLevelOf, sortable: true),
            TableColumns.Source<ThingDef>(def => def, ComponentTable.TableColumnWidth.Fill())
        ];

        _draftColumns =
        [
            TableColumns.DrawnIcon<ApparelEntry>((r, e) => Widgets.ThingIcon(r, e.Item)),
            ComponentTable.TableColumn<ApparelEntry>.Text("Label", e => CrumbInfo.Label(e.Def),
                ComponentTable.TableColumnWidth.Fill(3f), comparison: StringComparison.CurrentCultureIgnoreCase,
                sortable: true),
            ComponentTable.TableColumn<ApparelEntry>.Text("Tech level", e => TechLevelOf(e.Def), sortable: true),
            TableColumns.Source<ApparelEntry>(e => e.Def, ComponentTable.TableColumnWidth.Fill()),
            new ComponentTable.TableColumn<ApparelEntry>("", DrawRemove)
            {
                Width = ComponentTable.TableColumnWidth.Fixed(36f)
            }
        ];

        CreateFilters();
    }

    /// <summary>
    ///     Same as Dialog_CreateXenotype
    /// </summary>
    public override Vector2 InitialSize => new(Mathf.Min(UI.screenWidth, 1036), UI.screenHeight - 4);

    protected override string Title => "Apparel picker";

    public override void PreOpen()
    {
        base.PreOpen();
        // A stray click would throw away what was chosen.
        closeOnClickedOutside = false;
    }

    public override void DoWindowContents(UIBranch b)
    {
        Refresh();

        b.Div(b3 =>
        {
            b3.Div(DrawItems, style: Column().Grow().MinHeight(0f));
            b3.Div(DrawDraft, style: Column().Shrink(0f).Gap(4f));
            b3.Div(DrawSelected, style: Column().Shrink(0f));
            b3.Div().Height(1f).Paint(r => ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider))
                .MarginBottom(-8f);
            b3.Div(DrawButtons, style: Row(GenUI.GapTiny).ItemsCenter().Height(30f).Shrink(0f));
        }, draw: CloseIssuesOnPress, style: Column(GenUI.Gap).Flex1().MinHeight(0f).Padding(8f));
    }

    private void DrawItems(UIBranch b)
    {
        b.Heading("Items", true);
        b.Div(b2 =>
        {
            b2.Div(b3 =>
            {
                if (_filtersOpen) DrawFilters(b3);

                b3.Table(_view, _itemColumns, new ComponentTable.TableOptions<ThingDef>
                {
                    RowKey = def => def.defName,
                    DrawRow = (r, def, _) => DrawItemRow(r, def),
                    OnRowClick = def => Select(_draft.Toggle(def)),
                    Handle = _items
                }, Box().Flex1().MinHeight(0f));
            }, style: Row(GenUI.GapTiny).Flex1().MinHeight(0f));

            b2.Div(b3 =>
            {
                b3.Button(_filtersOpen ? "hide filters" : "show filters", size: ComponentSize.Small,
                    onClick: _ => _filtersOpen = !_filtersOpen);
                b3.Input(_query, v =>
                {
                    _query = v;
                    _viewDirty = true;
                }, placeholder: "Search...", size: ComponentSize.Small, autoFocus: true);
            }, style: Row().JustifyBetween().Shrink(0f));
        }, style: Column(4f).Grow().MinHeight(240f));
    }

    private void DrawFilters(UIBranch b)
    {
        b.Div(panel =>
        {
            panel.Text("Filters");
            panel.Div(list =>
            {
                foreach (var filter in _filters) filter.DrawFilter(list);
            }, style: Column(GenUI.GapTiny).Flex1().MinHeight(0f).OverflowYAuto());
            panel.Button("Reset all", size: ComponentSize.Small, onClick: _ => CreateFilters())
                .SelfStart();
        }, style: Column(GenUI.GapTiny).Width(FiltersWidth).FlexNone());
    }

    private void DrawDraft(UIBranch b)
    {
        b.Heading("Current apparel");
        b.Table(_draftView, _draftColumns, new ComponentTable.TableOptions<ApparelEntry>
        {
            RowKey = e => e.Item.ThingID,
            DrawRow = (r, e, _) => DrawDraftRow(r, e),
            OnRowClick = e =>
            {
                Select(e);
                _items.ScrollIntoView(e.Def);
            },
            RowTooltip = DraftTooltip,
            Handle = _worn,
            EmptyText = "Nothing worn"
        }, style: Box().Height(ComponentTable.TableHeight(DraftRows + 2)));

        var entries = _draft.Entries;
        var added = entries.Count(e => e.State == ApparelState.Added);
        var removed = entries.Count(e => e.State == ApparelState.Removed);
        var changed = entries.Count(e => e.State == ApparelState.Changed);
        b.Text($"+{added} -{removed} ~{changed}").Font(GameFont.Tiny).TextColor(ColoredText.SubtleGrayColor)
            .PadX(8f).PadY(0f)
            .Paint(r =>
            {
                Widgets.DrawLightHighlight(r);
                Widgets.DrawHighlightIfMouseover(r);
            }).SelfEnd().Anchor(TextAnchor.MiddleCenter).Tooltip(() =>
                "Summary\n\n".Colorize(ColoredText.TipSectionTitleColor) +
                $"- {added} item(s) added\n- {removed} item(s) removed\n- {changed} item(s) changed");
    }

    private void DrawSelected(UIBranch b)
    {
        b.Heading("Selected item", true);
        b.Div(b2 =>
        {
            if (_selected == null)
                b2.Text("No item selected",
                    Box().TextColor(ColoredText.SubtleGrayColor).Anchor(TextAnchor.MiddleCenter).WidthFull()
                        .HeightFull());
            else
                // Keyed by the piece, so what a control remembers does not carry over to the next one.
                b2.Div(b3 => ThingPanel.Draw(b3, _selected.Item, _ctx), style: Column().WidthFull(),
                    id: _selected.Item.ThingID);
        }, style: Column().MinHeight((UIUtility.ButtonHeight + GenUI.GapTiny) * 3 - GenUI.GapTiny));
    }

    private void DrawButtons(UIBranch b)
    {
        DrawIssues(b, _draft.Issues());

        b.Button("Cancel", variant: ComponentVariant.Ghost, color: ComponentColor.Error, onClick: _ => Close())
            .PadX(8f).MarginLeft(Dimension.Auto());
        b.Button("Apply", disabled: !_draft.HasChanges, onClick: _ =>
        {
            if (!_draft.HasChanges) return;
            _draft.Apply();
            Close();
        }).Width(ApplyWidth);
    }

    // A button with the number of issues, while there are any, that opens the list of them.
    private void DrawIssues(UIBranch b, IReadOnlyList<PickerIssue<ApparelEntry>> issues)
    {
        if (issues.Count == 0)
        {
            _issuesOpen = false;
            return;
        }

        b.Div(anchor =>
        {
            anchor.Button($"{issues.Count} ⚠️", variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                    color: ComponentColor.Warning, onClick: _ => _issuesOpen = !_issuesOpen)
                .Tooltip(() => "What is worth knowing before applying. None of it stops Apply.");
            if (!_issuesOpen) return;

            anchor.Div(popover =>
                {
                    for (var i = 0; i < issues.Count; i++) DrawIssue(popover, issues[i], i);
                }, draw: r => Widgets.DrawBoxSolidWithOutline(r, ProfilerGui.WindowBackground, ProfilerGui.Divider),
                style: IssuesStyle).Overlay();
        }, draw: r => _issuesButton = r, style: Column());
    }

    private void DrawIssue(UIBranch b, PickerIssue<ApparelEntry> issue, int index)
    {
        var entry = issue.Row;
        var line = b.Div(
            content => content.Text(issue.Text, Box().TextColor(ComponentColor.Warning.ToColor())), draw: r =>
            {
                if (entry == null) return;
                Widgets.DrawHighlightIfMouseover(r);
                MouseoverSounds.DoRegion(r);
            }, style: IssueStyle, id: $"issue{index}");
        if (entry == null) return;

        line.OnClick(_ =>
        {
            Select(entry);
            _items.ScrollIntoView(entry.Def);
            _worn.ScrollIntoView(entry);
        });
    }

    // A press anywhere else closes the list of issues, and still does what it does there; the button closes it
    // itself. A press on the list is hidden from what is under it, so this never sees one.
    private void CloseIssuesOnPress(Rect window)
    {
        var e = Event.current;
        if (e.type == EventType.MouseDown && !_issuesButton.Contains(e.mousePosition)) _issuesOpen = false;
    }

    private void DrawItemIcon(Rect r, ThingDef def)
    {
        // A piece of the draft shows its own material, color and style.
        if (_draft.EntryFor(def) is { } entry) Widgets.ThingIcon(r, entry.Item);
        else ItemPicker.DrawDefIcon(r, def);
    }

    private void DrawItemRow(Rect r, ThingDef def)
    {
        // Worn or picked: whatever the second table lists.
        if (_draft.EntryFor(def) is { State: not ApparelState.Dropped }) Widgets.DrawHighlightSelected(r);
        if (_selected?.Def == def) Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
    }

    private void DrawRemove(UIBranch cell, ApparelEntry entry)
    {
        cell.Button("×", variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                disabled: entry.State == ApparelState.Removed, onClick: _ => _draft.Remove(entry), id: "remove")
            .Tooltip(() => entry.Original != null
                ? "Takes it off. It is destroyed on Apply."
                : "Takes it out of the draft.");
    }

    private void DrawDraftRow(Rect r, ApparelEntry entry)
    {
        Color? color = entry.State switch
        {
            ApparelState.Added => Colors.Success,
            ApparelState.Removed => Colors.Error,
            ApparelState.Changed => Colors.Info,
            ApparelState.Overridden => ComponentColor.Warning.ToColor(),
            _ => null
        };
        if (color is { } c) Widgets.DrawRectFast(r, c with { a = StateAlpha });
        if (_selected == entry) Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
    }

    private static string DraftTooltip(ApparelEntry entry)
    {
        var state = entry.State switch
        {
            ApparelState.Added => "Will be put on.",
            ApparelState.Removed => (entry.ReplacedBy != null
                ? $"Will be destroyed: {entry.ReplacedBy.Def.label} takes its place."
                : "Will be destroyed.").Colorize(Colors.Error),
            ApparelState.Changed => "Will be changed.",
            ApparelState.Overridden => $"Will not be put on: {entry.ReplacedBy!.Def.label} takes its place."
                .Colorize(ComponentColor.Warning.ToColor()),
            _ => "Worn, and stays as it is."
        };
        return $"{entry.Item.LabelCap}\n{state}";
    }

    private static string TechLevelOf(ThingDef def)
    {
        return def.techLevel.ToString().ReadableCamelCase();
    }

    private void CreateFilters()
    {
        _filters =
        [
            new RowFilter_DefContentSource<ThingDef>(),
            new RowFilter_Property<ThingDef>("Tech level", TechLevelOf),
            new RowFilter_Property<ThingDef>("Layer", d => d.apparel.layers.Select(l => l.LabelCap.ToString())),
            new RowFilter_Property<ThingDef>("Covers",
                d => d.apparel.bodyPartGroups.Select(g => g.LabelCap.ToString())),
            new RowFilter_StuffCategory(),
            // Against the draft: what it would wear is what a pick would replace.
            new RowFilter_Wearable(def => !_draft.Replaced(def).Any())
        ];
        foreach (var filter in _filters) filter.Setup(_defs, () => _viewDirty = true);
        _viewDirty = true;
    }

    // Builds the rows of both tables again when the draft, the search or a filter changed.
    private void Refresh()
    {
        var changed = _version != _draft.Version;
        if (!changed && !_viewDirty) return;
        _version = _draft.Version;
        _viewDirty = false;

        if (changed) _draftView = [.. _draft.Entries.Where(e => e.State != ApparelState.Dropped)];

        // What is in the draft always shows, so it can be found and toggled whatever is filtered.
        var drafted = _draftView.Select(e => e.Def).ToHashSet();
        _view =
        [
            .. _defs.Where(d => drafted.Contains(d) ||
                                (_filters.All(f => f.Passes(d)) &&
                                 (_query.NullOrEmpty() ||
                                  d.label?.IndexOf(_query, StringComparison.OrdinalIgnoreCase) >= 0)))
        ];
    }

    private void Select(ApparelEntry entry)
    {
        _selected = entry;
        SoundDefOf.Click.PlayOneShotOnCamera();
    }
}