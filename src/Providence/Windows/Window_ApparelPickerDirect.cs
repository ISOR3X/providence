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
///     <see cref="Window_ApparelPicker" /> without the draft: all the apparel the pawn can wear, what it wears, a picture
///     of the pawn and the selected piece to edit. A click on an item puts it on or takes it off at once; a click on a
///     piece in the second table selects it and scrolls to it in the first. Done keeps what was changed; closing the
///     window any other way puts back what the pawn wore (see <see cref="ApparelSession" />).
/// </summary>
public class Window_ApparelPickerDirect : OwnedWindow
{
    private const float FiltersWidth = 220f;
    private const float DoneWidth = 120f;
    private const float PortraitSize = 128f;
    private const int WornRows = 6;

    // Hangs above the issues button, which sits at the left, so it opens to the right of it.
    private static readonly Style IssuesStyle = Column(GenUI.GapTiny).Absolute()
        .InsetBottom(UIUtility.ButtonHeight + GenUI.GapTiny).InsetLeft(0f).Width(360f).MaxHeight(180f)
        .Padding(GenUI.GapTiny).OverflowYAuto();

    private static readonly Style IssueStyle = Box().WidthFull().Shrink(0f).Padding(2f);

    private readonly Pawn _pawn;
    private readonly IEditorContext _ctx;
    private readonly ApparelSession _session;

    private readonly IReadOnlyList<ThingDef> _defs;
    private readonly IReadOnlyList<ComponentTable.TableColumn<ThingDef>> _itemColumns;
    private readonly IReadOnlyList<ComponentTable.TableColumn<Apparel>> _wornColumns;
    private readonly ComponentTable.TableHandle<ThingDef> _items = new();
    private readonly ComponentTable.TableHandle<Apparel> _worn = new();

    private List<RowFilter<ThingDef>> _filters = [];
    private bool _filtersOpen;
    private string _query = "";
    private Apparel? _selected;
    private Rot4 _facing = Rot4.South;
    private bool _kept;
    private bool _issuesOpen;
    private Rect _issuesButton;

    // New lists whenever what they hold changes: a table remembers its sorted rows for as long as it is given the
    // same list.
    private IReadOnlyList<ThingDef> _view = [];
    private IReadOnlyList<Apparel> _wornView = [];
    private bool _viewDirty = true;
    private int _version = -1;

    public Window_ApparelPickerDirect(Pawn pawn, IEditorContext ctx) : base(ctx.Window)
    {
        _pawn = pawn;
        _ctx = ctx;
        _session = new ApparelSession(pawn);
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

        _wornColumns =
        [
            TableColumns.DrawnIcon<Apparel>((r, a) => Widgets.ThingIcon(r, a)),
            ComponentTable.TableColumn<Apparel>.Text("Label", a => CrumbInfo.Label(a.def),
                ComponentTable.TableColumnWidth.Fill(3f), comparison: StringComparison.CurrentCultureIgnoreCase,
                sortable: true),
            ComponentTable.TableColumn<Apparel>.Text("Tech level", a => TechLevelOf(a.def), sortable: true),
            TableColumns.Source<Apparel>(a => a.def, ComponentTable.TableColumnWidth.Fill()),
            TableColumns.DeleteButton<Apparel>(a => _session.TakeOff(a), "Takes it off.")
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
        // A stray click or Enter would throw away what was changed.
        closeOnClickedOutside = false;
        closeOnAccept = false;
        // So the pawn does not change clothes, or react to them, while they are being tried on.
        forcePause = true;
    }

    public override void PostClose()
    {
        base.PostClose();
        // Every way of closing lands here (X, Escape, Cancel, the owner closing), so all of them put things back.
        if (!_kept) _session.Revert();
    }

    public override void DoWindowContents(UIBranch b)
    {
        _session.RedrawIfEdited();
        Refresh();

        b.Div(b3 =>
        {
            b3.Div(DrawItems, style: Column().Grow().MinHeight(0f));
            b3.Div(DrawWorn, style: Column().Shrink(0f).Gap(4f));
            b3.Div(b4 =>
            {
                b4.Div(DrawPreview, style: Column().Width(PortraitSize).FlexNone());
                b4.Div(DrawSelected, style: Column().Flex1().MinWidth(0f));
            }, style: Row(GenUI.Gap).Shrink(0f));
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
                    OnRowClick = def => Select(_session.Toggle(def)),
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

    private void DrawWorn(UIBranch b)
    {
        b.Heading("Current apparel");
        b.Table(_wornView, _wornColumns, new ComponentTable.TableOptions<Apparel>
        {
            RowKey = a => a.ThingID,
            DrawRow = (r, a, _) => DrawWornRow(r, a),
            OnRowClick = a =>
            {
                Select(a);
                _items.ScrollIntoView(a.def);
            },
            RowTooltip = a => a.LabelCap,
            Handle = _worn,
            EmptyText = "Nothing worn"
        }, style: Box().Height(ComponentTable.TableHeight(WornRows)));
    }

    private void DrawPreview(UIBranch b)
    {
        b.Heading("Preview", true);
        b.PawnPortrait(_pawn, _facing, style: Box().Size(PortraitSize, PortraitSize))
            .OnClick(_ => _facing = _facing.Rotated(RotationDirection.Clockwise))
            .Tooltip(() => "Click to turn.");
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
                b2.Div(b3 => ThingPanel.Draw(b3, _selected, _ctx), style: Column().WidthFull(),
                    id: _selected.ThingID);
        }, style: Column().MinHeight((UIUtility.ButtonHeight + GenUI.GapTiny) * 3 - GenUI.GapTiny));
    }

    private void DrawButtons(UIBranch b)
    {
        DrawIssues(b, _session.Issues());

        b.Button("Cancel", variant: ComponentVariant.Ghost, color: ComponentColor.Error, onClick: _ => Close())
            .PadX(8f).MarginLeft(Dimension.Auto()).Tooltip(() => "Puts back what the pawn wore.");
        b.Button("Done", onClick: _ =>
        {
            _kept = true;
            _session.Keep();
            Close();
        }).Width(DoneWidth);
    }

    // A button with the number of issues, while there are any, that opens the list of them.
    private void DrawIssues(UIBranch b, IReadOnlyList<PickerIssue<Apparel>> issues)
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
                .Tooltip(() => "What is worth knowing about these changes.");
            if (!_issuesOpen) return;

            anchor.Div(popover =>
                {
                    for (var i = 0; i < issues.Count; i++) DrawIssue(popover, issues[i], i);
                }, draw: r => Widgets.DrawBoxSolidWithOutline(r, ProfilerGui.WindowBackground, ProfilerGui.Divider),
                style: IssuesStyle).Overlay();
        }, draw: r => _issuesButton = r, style: Column());
    }

    private void DrawIssue(UIBranch b, PickerIssue<Apparel> issue, int index)
    {
        var piece = issue.Row;
        var line = b.Div(
            content => content.Text(issue.Text, Box().TextColor(ComponentColor.Warning.ToColor())), draw: r =>
            {
                if (piece == null) return;
                Widgets.DrawHighlightIfMouseover(r);
                MouseoverSounds.DoRegion(r);
            }, style: IssueStyle, id: $"issue{index}");
        if (piece == null) return;

        line.OnClick(_ =>
        {
            Select(piece);
            _items.ScrollIntoView(piece.def);
            _worn.ScrollIntoView(piece);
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
        // A piece that is or was worn shows its own material, color and style.
        if (_session.PieceOf(def) is { } piece) Widgets.ThingIcon(r, piece);
        else ItemPicker.DrawDefIcon(r, def);
    }

    private void DrawItemRow(Rect r, ThingDef def)
    {
        if (_session.WornOf(def) != null) Widgets.DrawHighlightSelected(r);
        if (_selected?.def == def) Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
    }

    private void DrawWornRow(Rect r, Apparel apparel)
    {
        if (_selected == apparel) Widgets.DrawBoxSolidWithOutline(r, Color.clear, Colors.Focus);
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
            new RowFilter_Wearable(def => !_session.Replaced(def).Any())
        ];
        foreach (var filter in _filters) filter.Setup(_defs, () => _viewDirty = true);
        _viewDirty = true;
    }

    // Builds the rows of both tables again when what is worn, the search or a filter changed.
    private void Refresh()
    {
        var changed = _version != _session.Version;
        if (!changed && !_viewDirty) return;
        _version = _session.Version;
        _viewDirty = false;

        if (changed) _wornView = [.. _session.Worn];

        // What is or was worn always shows, so it can be found and put back whatever is filtered.
        _view =
        [
            .. _defs.Where(d => _session.PieceOf(d) != null ||
                                (_filters.All(f => f.Passes(d)) &&
                                 (_query.NullOrEmpty() ||
                                  d.label?.IndexOf(_query, StringComparison.OrdinalIgnoreCase) >= 0)))
        ];
    }

    private void Select(Apparel apparel)
    {
        _selected = apparel;
        SoundDefOf.Click.PlayOneShotOnCamera();
    }
}