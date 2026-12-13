using System.Text.RegularExpressions;
using LudeonTK;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Void;

/// <summary>
///     One tab per component, each showing its variants and states side by side, and one each for styling and for what
///     draws over or is cut off by what.
/// </summary>
internal class Window_ComponentShowcase : Window
{
    private const string Paragraph =
        "The quick brown fox jumps over the lazy dog while a second, much longer sentence keeps going so that the " +
        "paragraph wraps onto several lines whenever the container is narrow.";

    // Shared by every section, so these stay shared instances. The styles used once are written inline.
    private static readonly Style RowStyle = Box().Flex().FlexWrap().ItemsCenter().Gap(GenUI.GapSmall);
    private static readonly Style GroupStyle = Column(GenUI.GapTiny);

    private static readonly Style HeadingStyle = Box().Font(GameFont.Medium);
    private static readonly Style HintStyle = Box().Font(GameFont.Tiny).TextColor(new Color(1f, 1f, 1f, 0.6f));
    private static readonly Style TinyStyle = Box().Font(GameFont.Tiny);
    private static readonly Style MediumStyle = Box().Font(GameFont.Medium);
    private static readonly Style ColoredStyle = Box().TextColor(new Color(0.5f, 0.85f, 0.5f));

    private static readonly Style BoxedTextStyle = Box().W(200f).Anchor(TextAnchor.UpperLeft);
    private static readonly Style NoWrapStyle = Box().W(120f).NoWrap();
    private static readonly Style CenteredStyle = Box().Size(200f, 40f).Anchor(TextAnchor.MiddleCenter);
    private static readonly Style RightStyle = Box().Size(200f, 40f).Anchor(TextAnchor.MiddleRight);

    private static readonly Style ItemTextStyle = Box().Grow().Anchor(TextAnchor.MiddleLeft);
    private static readonly Style WideInputStyle = Box().W(320f);
    private static readonly Style ListBoxStyle = Box().W(320f);

    private static readonly ComponentTable.TableColumn<Person>[] Columns =
    [
        ComponentTable.TableColumn<Person>.Text("Name", p => p.Name, ComponentTable.TableColumnWidth.Fill(2f),
            sortable: true),
        new("Age", (cell, p) => cell.Text(p.Age.ToString(), NoWrapStyle))
        {
            Width = ComponentTable.TableColumnWidth.Fixed(60f),
            SortKey = p => p.Age
        },
        ComponentTable.TableColumn<Person>.Text("Job", p => p.Job, sortable: true)
    ];

    private static readonly Tab[] AllTabs = (Tab[])Enum.GetValues(typeof(Tab));

    private static readonly string[] Sections = ["General", "Health", "Gear"];

    private static readonly Color[] Swatches =
    [
        Color.white, new(0.9f, 0.4f, 0.4f), new(0.95f, 0.75f, 0.3f), new(0.5f, 0.85f, 0.5f), new(0.4f, 0.65f, 0.95f),
        new(0.7f, 0.5f, 0.9f)
    ];

    private static readonly Color PanelColor = new(1f, 1f, 1f, 0.06f);

    private static readonly Action<Rect> Border = static r => Widgets.DrawBox(r);

    private static readonly Regex DigitsOnly = new(@"^\d*$");

    private readonly List<string> _listItems = Enumerable.Range(1, 200).Select(i => $"Item {i}").ToList();

    private readonly List<Person> _people =
    [
        new("Alice", 31, "Cook"), new("Bruno", 27, "Miner"), new("Chen", 45, "Doctor"),
        new("Dara", 19, "Hauler"), new("Eli", 38, "Crafter"), new("Farah", 52, "Researcher"),
        new("Gus", 23, "Hunter"), new("Hana", 34, "Builder"), new("Ivo", 41, "Warden"),
        new("Jun", 29, "Grower"), new("Kira", 36, "Artist"), new("Lev", 48, "Smith")
    ];

    private readonly HashSet<Person> _selected = [];
    private readonly ComponentTable.TableSortState<Person> _sort = new();

    private readonly UITree _tree = new();
    private bool _bottomOpen;

    private bool _checked = true;

    private int _clicks;
    private bool _collapseA = true;
    private bool _collapseB;
    private string _digits = "12345";
    private string _event = "nothing yet";
    private string _ghost = "Ghost input";
    private bool _hints = true;
    private string _large = "Large";
    private int _lastPicked = -1;
    private bool _leftOpen = true;
    private string _limited = "max 8";
    private int _menuRow = -1;
    private string _mode = "Include";
    private string _name = "Randy";
    private int _negative = -3;
    private int _number = 5;
    private int _numberFrozen = 10;
    private int _numberLarge = 42;
    private int _numberSmall = 7;
    private float _panelWidth = 140f;
    private int _picked = 3;
    private string _plain = "Some text";
    private bool _popover;
    private string _popoverName = "Randy";
    private string? _selectedItem;
    private Color _selectedColor = Swatches[1];
    private bool _rightOpen;
    private int _scale = 64;
    private string _section = Sections[0];
    private string _small = "Small";
    private int _stepped = 50;
    private Color _swatch = Swatches[3];
    private Tab _tab = Tab.Text;

    public Window_ComponentShowcase()
    {
        resizeable = true;
        draggable = true;
        doCloseX = true;
        absorbInputAroundWindow = false;
        closeOnClickedOutside = false;
    }

    public override Vector2 InitialSize => new(760f, 760f);
    public override bool IsDebug => true;

    [DebugAction("Void", "Open component showcase", allowedGameStates = AllowedGameStates.Invalid)]
    public static void Open()
    {
        if (Find.WindowStack.IsOpen<Window_ComponentShowcase>())
            Find.WindowStack.TryRemove(typeof(Window_ComponentShowcase));
        else Find.WindowStack.Add(new Window_ComponentShowcase());
    }

    /// <summary>Shows a tab with its popovers open, for the test that draws them all.</summary>
    internal void ShowEverything(Tab tab)
    {
        (_tab, _popover, _menuRow) = (tab, true, 1);
    }

    public override void DoWindowContents(Rect inRect)
    {
        _tree.Build(b =>
        {
            b.Tabs(AllTabs, _tab, t => t.ToString(), t => _tab = t).Shrink(0f).Gap(GenUI.GapTiny).OverflowXAuto()
                .PB(12f)
                .Paint(r => Widgets.DrawLineHorizontal(r.x, r.yMax, r.width, ProfilerGui.Divider));

            // A fresh id per tab, so one tab's nodes and state never leak into another's.
            b.Div(page =>
                {
                    switch (_tab)
                    {
                        case Tab.Text: TextTab(page); break;
                        case Tab.Button: ButtonTab(page); break;
                        case Tab.Icon: IconTab(page); break;
                        case Tab.Input: InputTab(page); break;
                        case Tab.InputNumber: InputNumberTab(page); break;
                        case Tab.Collapsible: CollapsibleTab(page); break;
                        case Tab.List: ListTab(page); break;
                        case Tab.Table: TableTab(page); break;
                        case Tab.Checkbox: CheckboxTab(page); break;
                        case Tab.Slider: SliderTab(page); break;
                        case Tab.FormField: FormFieldTab(page); break;
                        case Tab.Tabs: TabsTab(page); break;
                        case Tab.HorizontalList: HorizontalListTab(page); break;
                        case Tab.Panels: PanelsTab(page); break;
                        case Tab.Menus: MenusTab(page); break;
                        case Tab.Popover: PopoverTab(page); break;
                        case Tab.SelectMenu: SelectMenuTab(page); break;
                        case Tab.Styling: StylingTab(page); break;
                        case Tab.Layers: LayersTab(page); break;
                    }
                }, style: Column(GenUI.GapSmall).Flex1().MinH(0f).OverflowYAuto().PY(GenUI.GapTiny)
                    .PX(GenUI.GapSmall), id: $"page{_tab}");
        }, Column(GenUI.GapSmall).SizeFull());

        _tree.Draw(inRect);
    }

    private static void Section(UIBranch b, string title, string hint, Action<UIBranch> content)
    {
        b.Div(g =>
        {
            g.Text(title, HeadingStyle);
            g.Text(hint, HintStyle);
            g.Div(content, style: RowStyle);
        }, style: GroupStyle, id: title);
    }

    private void TextTab(UIBranch page)
    {
        Section(page, "Font sizes", "Style.fontSize picks the game font.", r =>
        {
            r.Text("Tiny", TinyStyle);
            r.Text("Small (default)");
            r.Text("Medium", MediumStyle);
        });
        Section(page, "Color", "Style.color tints the text.", r =>
        {
            r.Text("Info text").TextColor(ComponentColor.Info.ToColor());
            r.Text("Error text").TextColor(ComponentColor.Error.ToColor());
            r.Text("Warning text").TextColor(ComponentColor.Warning.ToColor());
            r.Text("Success text").TextColor(ComponentColor.Success.ToColor());
        });
        Section(page, "Wrapping", "Wraps by default. With wordWrap = false the text is truncated to its width.", r =>
        {
            r.Text(Paragraph, BoxedTextStyle);
            r.Text(Paragraph, NoWrapStyle);
        });
        Section(page, "Alignment", "Style.textAnchor inside a box of fixed size.", r =>
        {
            r.Text("Middle center", CenteredStyle);
            r.Text("Middle right", RightStyle);
        });
    }

    private void ButtonTab(UIBranch page)
    {
        var icon = TexButton.Plus;
        Section(page, "Variants", "Solid has the game's button background, Soft is a flat chip, Ghost only highlights.",
            r =>
            {
                r.Button("Solid", onClick: _ => Click("Solid"));
                r.Button("Ghost", variant: ComponentVariant.Ghost, onClick: _ => Click("Ghost"));
                r.Button("Soft", variant: ComponentVariant.Soft, onClick: _ => Click("Soft"));
            });
        Section(page, "Colors", "Solid tints the background; both color the label.", r =>
        {
            var w = 160f;
            r.Div(b2 =>
            {
                foreach (var c in Enum.GetValues<ComponentColor>())
                    b2.Div(b3 =>
                    {
                        foreach (var v in Enum.GetValues<ComponentVariant>())
                        {
                            b3.Button(c + " " + v, color: c, onClick: _ => Click($"Solid {c}"), id: $"solid{c}",
                                    variant: v)
                                .W(w);
                            b3.Button(c + " " + v, color: c, disabled: true, variant: v)
                                .W(w);
                        }
                    }).Row(8f);
            }).Column(8f);
        });
        Section(page, "Sizes", "Small, Default and Large have fixed heights and fonts.", r =>
        {
            r.Button("Small", size: ComponentSize.Small, onClick: _ => Click("Small"));
            r.Button("Default", onClick: _ => Click("Default"));
            r.Button("Large", size: ComponentSize.Large, onClick: _ => Click("Large"));
        });
        Section(page, "Icons", "An icon with a label, or alone for a square button.", r =>
        {
            r.Button("With icon", icon, onClick: _ => Click("With icon"));
            r.Button(icon: icon, onClick: _ => Click("Icon only"));
            r.Button(icon: icon, variant: ComponentVariant.Ghost, onClick: _ => Click("Ghost icon only"));
            r.Button("Tinted", icon, new Color(0.5f, 0.85f, 0.5f), _ => Click("Tinted"));
        });
        Section(page, "Disabled", "No hover state, and the click is ignored.", r =>
        {
            r.Button("Disabled", disabled: true, onClick: _ => Click("Disabled"));
            r.Button("Disabled ghost", variant: ComponentVariant.Ghost, disabled: true,
                onClick: _ => Click("Disabled"));
        });
        Section(page, "Block", "Fills the width of its parent.",
            r => r.Button("Block", block: true, onClick: _ => Click("Block")));
        Section(page, "Content", "Anything can go in a button. Text in it takes the button's font and color.", r =>
        {
            r.Button(onClick: _ => Click("Content"), content: c =>
            {
                c.Icon(TexButton.Info);
                c.Text("Name");
                c.Text("detail").Font(GameFont.Tiny).TextColor(ProfilerGui.TextFaint);
            }, id: "content");
            r.Button(disabled: true, content: c => c.Text("Disabled content"), id: "disabledContent");
        });
        Section(page, "Click and hover",
            "A click tells which keys were held. OnHover, Tooltip and Paint add to what the button already does.", r =>
            {
                r.Button("Shift click me", onClick: e => Click(e.Shift ? "with Shift" : "without Shift"));
                r.Button("Two tooltips", onClick: _ => Click("Two tooltips"))
                    .Tooltip(() => "The first tooltip.")
                    .Tooltip(() => "And a second one.")
                    .OnHover(Border);
            });
        page.Text($"Last click: {_event}   total clicks: {_clicks}", HintStyle);
    }

    private void IconTab(UIBranch page)
    {
        Section(page, "Sizes", "Small and Default are 18 px, Large is the game's small icon size.", r =>
        {
            r.Icon(TexButton.Info, size: ComponentSize.Small);
            r.Icon(TexButton.Info);
            r.Icon(TexButton.Info, size: ComponentSize.Large);
        });
        Section(page, "Color", "iconColor tints the texture.", r =>
        {
            r.Icon(TexButton.Plus, Color.white);
            r.Icon(TexButton.Plus, new Color(0.5f, 0.85f, 0.5f));
            r.Icon(TexButton.Plus, new Color(0.9f, 0.4f, 0.4f));
        });
    }

    private void InputTab(UIBranch page)
    {
        Section(page, "Variants", "The value passed in is the source of truth; onChange gets the typed text.", r =>
        {
            r.Input(_plain, v => _plain = v, id: "plain");
            r.Input(_ghost, v => _ghost = v, variant: ComponentVariant.Ghost, id: "ghost");
        });
        Section(page, "Sizes", "", r =>
        {
            r.Input(_small, v => _small = v, size: ComponentSize.Small, id: "small");
            r.Input(_plain, v => _plain = v, id: "default");
            r.Input(_large, v => _large = v, size: ComponentSize.Large, id: "large");
        });
        Section(page, "Validation", "maxLength 8 and a digits-only pattern reject the edit; the field keeps its value.",
            r =>
            {
                r.Input(_limited, v => _limited = v, 8, placeholder: "Up to 8 characters", id: "limited");
                r.Input(_digits, v => _digits = v, pattern: DigitsOnly, placeholder: "Digits only", id: "digits");
            });
        Section(page, "Disabled", "", r => r.Input("Cannot edit", _ => { }, disabled: true, id: "disabled"));
        Section(page, "Style", "A wider field through Style.width.", r =>
            r.Input(_plain, v => _plain = v, style: WideInputStyle, id: "wide"));
    }

    private void InputNumberTab(UIBranch page)
    {
        Section(page, "Default", "Type, use the arrows (hold to repeat), or scroll. Shift scrolls by 5.", r =>
        {
            r.InputNumber(_number, v => _number = v, id: "default");
            r.Text($"Value: {_number}");
        });
        Section(page, "Range", "Typing through an out-of-range value is allowed; it is clamped on blur.", r =>
        {
            r.InputNumber(_numberSmall, v => _numberSmall = v, 0, 10, id: "range");
            r.Text("0 to 10");
        });
        Section(page, "Negative", "A minimum below zero also accepts a leading minus.", r =>
        {
            r.InputNumber(_negative, v => _negative = v, -10, 10, id: "negative");
            r.Text($"Value: {_negative}");
        });
        Section(page, "Sizes", "", r =>
        {
            r.InputNumber(_numberSmall, v => _numberSmall = v, 0, 10, size: ComponentSize.Small, id: "small");
            r.InputNumber(_numberLarge, v => _numberLarge = v, size: ComponentSize.Large, id: "large");
        });
        Section(page, "Step", "The arrows and the wheel move by 25; Shift scrolls by five steps.", r =>
        {
            r.InputNumber(_stepped, v => _stepped = v, 0, 1000, 25, id: "step");
            r.Text($"Value: {_stepped}");
        });
        Section(page, "Painted background", "Paint draws behind the field, here a bar for the value.", r =>
            r.InputNumber(_number, v => _number = v, 0, 20, variant: ComponentVariant.Ghost, id: "bar")
                .Paint(bar => Widgets.FillableBar(bar, Mathf.Clamp01(_number / 20f))));
        Section(page, "Disabled", "Arrows and scrolling do nothing.", r =>
            r.InputNumber(_numberFrozen, v => _numberFrozen = v, disabled: true, id: "disabled"));
        Section(page, "Rejected change", "This one ignores onChange, so it snaps back to 10.", r =>
            r.InputNumber(10, _ => { }, id: "rejected"));
    }

    private void CollapsibleTab(UIBranch page)
    {
        Section(page, "Own state", "Remembers whether it is open itself.", r =>
        {
            r.Collapsible("Closed by default", c => c.Text("Content that was hidden."), id: "closed");
            r.Collapsible("Open by default", c => c.Text("Content that is visible."), true, id: "open");
        });
        Section(page, "Controlled", "The caller owns the open flag.", r =>
        {
            r.Collapsible(_collapseA, v => _collapseA = v, "Controlled A", c => c.Text($"A is {_collapseA}"), id: "a");
            r.Collapsible(_collapseB, v => _collapseB = v, "Controlled B", c =>
            {
                c.Text($"B is {_collapseB}");
                c.Button("Close A", onClick: _ => _collapseA = false);
            }, id: "b");
        });
        Section(page, "Nested", "Each level keeps its own state.", r =>
        {
            r.Collapsible("Outer", outer =>
            {
                outer.Text("Outer content");
                outer.Collapsible("Inner", inner =>
                {
                    inner.Text("Inner content");
                    inner.InputNumber(_number, v => _number = v);
                }, id: "inner");
            }, true, id: "outer");
        });
    }

    private void ListTab(UIBranch page)
    {
        Section(page, "Virtualized", "200 items; only the rows in view (plus overscan) are built.", r =>
        {
            r.List(_listItems, (row, item) =>
            {
                row.Text(item, ItemTextStyle);
                row.Button("Pick", size: ComponentSize.Small, onClick: _ => _lastPicked = _listItems.IndexOf(item));
            }, 24f, item => item, style: ListBoxStyle.Merge(ListMaxItems(8, 24f)), id: "list");
            r.Text($"Picked: {(_lastPicked < 0 ? "none" : _listItems[_lastPicked])}");
        });
        Section(page, "Empty", "", r => r.List(Array.Empty<string>(), (row, item) => row.Text(item), id: "empty"));
        Section(page, "Rows", "rowNode gets each row's node: here stripes, a hover highlight, a tooltip and a click.",
            r =>
            {
                r.List(_listItems.Take(6).ToList(), (row, item) => row.Text(item, ItemTextStyle), 24f,
                    item => item, (node, item, i) =>
                    {
                        if (i % 2 == 1) node.Paint(Widgets.DrawLightHighlight);
                        node.OnHover(Widgets.DrawHighlight)
                            .Tooltip(() => $"Row {i + 1}")
                            .OnClick(_ => _lastPicked = _listItems.IndexOf(item));
                    },
                    style: ListBoxStyle, id: "zebra");
                r.Text($"Picked: {(_lastPicked < 0 ? "none" : _listItems[_lastPicked])}");
            });
    }

    private void TableTab(UIBranch page)
    {
        Section(page, "Sortable, multiple selection",
            "Click a header to cycle ascending, descending, off. Click rows to select them. " +
            "Uses the overload with options, with the standard row painting off to mark the selection.", r =>
            {
                r.Table(_people, Columns, new ComponentTable.TableOptions<Person>
                {
                    RowKey = p => p.Name,
                    Sort = _sort,
                    PaintRows = false,
                    DrawRow = (rect, p, index) => ComponentTable.TableRows.Paint(rect, index, _selected.Contains(p)),
                    OnRowClick = p =>
                    {
                        if (!_selected.Remove(p)) _selected.Add(p);
                    }
                }, ComponentTable.TableMaxRows(8), "table");
                r.Text($"Selected: {string.Join(", ", _selected.Select(p => p.Name).DefaultIfEmpty("none"))}",
                    HintStyle);
            });
        Section(page, "Simple overload", "The same painting and sorting, with the usual settings as arguments.", r =>
            r.Table(_people.Take(4).ToList(), Columns, id: "static"));
    }

    private void CheckboxTab(UIBranch page)
    {
        Section(page, "Checkbox", "The caller owns the value.", r =>
        {
            r.Checkbox(_checked, v => _checked = v, size: ComponentSize.Small, id: "small");
            r.Checkbox(_checked, v => _checked = v, id: "default");
            r.Checkbox(_checked, v => _checked = v, size: ComponentSize.Large, id: "large");
            r.Text(_checked ? "On" : "Off");
        });
        Section(page, "Disabled", "", r => r.Checkbox(_checked, _ => { }, true, id: "disabled"));
    }

    private void SliderTab(UIBranch page)
    {
        Section(page, "Slider", "A whole number between a minimum and a maximum, in steps.", r =>
        {
            r.Slider(_scale, v => _scale = v, 32, 128, 4);
            r.Text($"Value: {_scale}");
        });
        Section(page, "Disabled", "", r => r.Slider(_scale, _ => { }, 32, 128, disabled: true, id: "disabled"));
    }

    private void FormFieldTab(UIBranch page)
    {
        Section(page, "Fields", "A label and whatever goes next to it. Tooltips and hover go on the returned node.",
            r =>
                r.Div(form =>
                {
                    form.FormField("Name", f => f.Input(_name, v => _name = v))
                        .OnHover(Widgets.DrawHighlight).Tooltip(() => "A tooltip for the whole field.");
                    form.FormField("Number", f => f.InputNumber(_number, v => _number = v));
                    form.FormField("Disabled", f => f.Input("Cannot edit", _ => { }, disabled: true), disabled: true);
                    form.LabeledSlider("Scale", _scale, v => _scale = v, 32, 128, 4);
                    form.LabeledCheckbox("Click the label", _checked, v => _checked = v);
                }).Column(GenUI.GapTiny));
        Section(page, "Label width", "An automatic label takes the room that is left, so the widget sits at the end.",
            r => r.FormField("A label that fills the row", f => f.Checkbox(_checked, v => _checked = v),
                () => _checked = !_checked, Dimension.Auto()).W(320f));
    }

    private void TabsTab(UIBranch page)
    {
        Section(page, "Tabs", "The caller owns the selection. The bar at the top of this window is one too.", r =>
        {
            r.Tabs(Sections, _section, s => s, s => _section = s);
            r.Text($"Selected: {_section}");
        });
        Section(page, "Variants",
            "Ghost is a plain row of buttons, for sections. Soft sits in a sunken track like the frame profiler's segments, for modes.",
            r =>
            {
                r.Tabs(Sections, _section, s => s, s => _section = s, ComponentVariant.Ghost, id: "ghost");
                r.Tabs(Sections, _section, s => s, s => _section = s, ComponentVariant.Soft, id: "soft");
            });
        Section(page, "Solid", "The game's own tabs, opening into a menu section below them.", r =>
        {
            r.Div(box =>
            {
                box.Tabs(Sections, _section, s => s, s => _section = s, ComponentVariant.Solid, id: "solid");
                box.Div(panel => panel.Text($"Selected: {_section}"), style: Column().H(80f).P(GenUI.Gap))
                    .Paint(Widgets.DrawMenuSection);
            }, style: Column().W(450f));
        });
        Section(page, "Sizes", "Soft in each size; the filter panel would use Small.", r =>
        {
            r.Tabs(Sections, _section, s => s, s => _section = s, ComponentVariant.Soft,
                ComponentSize.Small, id: "soft-small");
            r.Tabs(Sections, _section, s => s, s => _section = s, ComponentVariant.Soft,
                ComponentSize.Default, id: "soft-default");
            r.Tabs(Sections, _section, s => s, s => _section = s, ComponentVariant.Soft,
                ComponentSize.Large, id: "soft-large");
            r.Tabs(Sections, _section, s => s, s => _section = s, ComponentVariant.Ghost,
                ComponentSize.Small, id: "ghost-small");
        });
        Section(page, "Two options", "A mode toggle such as Include / Exclude, in a narrow column.", r =>
            r.Tabs(["Include", "Exclude"], _mode, m => m, m => _mode = m, ComponentVariant.Soft,
                ComponentSize.Small, id: "mode"));
    }

    private void HorizontalListTab(UIBranch page)
    {
        Section(page, "Horizontal list",
            "100 items; only those in view are built. itemNode paints and clicks each one.",
            r =>
            {
                r.HorizontalList(_listItems.Take(100).ToList(), (cell, item) => cell.Text(item.Substring(5))
                        .Anchor(TextAnchor.MiddleCenter).SizeFull(), 40f, 8,
                    itemNode: (node, _, i) => node.Paint(cell =>
                    {
                        Widgets.DrawLightHighlight(cell);
                        Widgets.DrawHighlightIfMouseover(cell);
                        if (i == _picked) Widgets.DrawHighlightSelected(cell);
                    }).OnClick(_ => _picked = i),
                    style: Box().H(50f));
                r.Text($"Picked: {_picked + 1}");
            });
    }

    private void PanelsTab(UIBranch page)
    {
        Section(page, "Panel toggles", "A small button per side; the caller owns whether the panel is open.", r =>
        {
            r.PanelToggle(PanelSide.Left, _leftOpen, v => _leftOpen = v);
            r.PanelToggle(PanelSide.Bottom, _bottomOpen, v => _bottomOpen = v);
            r.PanelToggle(PanelSide.Right, _rightOpen, v => _rightOpen = v);
        });
        Section(page, "Splitter", "Drag the divider. The toggles above open and close the panels.", r =>
            r.Div(frame =>
            {
                frame.Div(row =>
                {
                    if (_leftOpen)
                    {
                        row.Div(p => p.Text($"{_panelWidth:0} px")).W(_panelWidth).FlexNone().P(GenUI.GapTiny)
                            .Background(PanelColor);
                        row.Splitter(_panelWidth, w => _panelWidth = w, 60f, 300f);
                    }

                    row.Div(p => p.Text("Content")).Flex1().P(GenUI.GapTiny);
                    if (_rightOpen)
                        row.Div(p => p.Text("Right")).W(80f).FlexNone().P(GenUI.GapTiny)
                            .Background(PanelColor);
                }).Row().Flex1().MinH(0f);
                if (_bottomOpen)
                    frame.Div(p => p.Text("Bottom")).H(30f).FlexNone().PX(GenUI.GapTiny).Background(PanelColor);
            }, Border).Column().Size(480f, 140f).P(1f));
    }

    private void MenusTab(UIBranch page)
    {
        Section(page, "Dropdown menu",
            "Clicking Save, Load or Export opens a submenu. Picking an item closes the whole menu; a " +
            "checkbox keeps it open. The arrows, Enter and Esc work without the mouse.", r =>
            {
                r.DropdownMenu((t, menu) => t.Button("Open menu", onClick: _ => menu.Toggle()), DemoMenu(),
                    id: "menu");
                r.DropdownMenu((t, menu) => t.HamburgerButton(menu.Toggle), DemoMenu(), id: "hamburger");
                r.Text($"Last click: {_event}", HintStyle);
            });
    }

    private void PopoverTab(UIBranch page)
    {
        Section(page, "Popover",
            "A window next to its trigger. A click elsewhere or Esc closes it, the trigger toggles it, and a text field " +
            "in it takes the keyboard.", r =>
            {
                r.Popover((t, popover) => t.Button("Rename", onClick: _ => popover.Toggle()), (p, popover) =>
                {
                    p.Text("Name").Font(GameFont.Tiny);
                    p.Input(_popoverName, v => _popoverName = v, autoFocus: true);
                    p.Button("Done", onClick: _ => popover.Close());
                });
                r.Text($"Name: {_popoverName}", HintStyle);
            });
        Section(page, "Sides", "The opposite side is taken where there is no room on screen.", r =>
        {
            foreach (var side in (PopoverSide[])Enum.GetValues(typeof(PopoverSide)))
                r.Popover((t, popover) => t.Button(side.ToString(), onClick: _ => popover.Toggle()),
                    (p, _) => p.Text($"On the {side.ToString().ToLowerInvariant()} of its button"),
                    side, PopoverAlign.Center, id: side.ToString());
        });
        Section(page, "In a scroll view",
            "Open one and scroll the box: the popover follows its row, and closes when the row is out of sight.", r =>
            {
                r.Div(view =>
                {
                    for (var i = 1; i <= 12; i++)
                    {
                        var index = i;
                        view.Popover(
                            (t, popover) => t.Button($"Row {index}", onClick: _ => popover.Toggle()),
                            (p, popover) =>
                            {
                                for (var option = 1; option <= 3; option++)
                                {
                                    var picked = $"row {index}, option {option}";
                                    p.Button($"Option {option}", variant: ComponentVariant.Ghost, onClick: _ =>
                                    {
                                        Click(picked);
                                        popover.Close();
                                    }, id: $"option{option}");
                                }
                            }, PopoverSide.Right, width: 160f, id: $"popoverRow{index}");
                    }
                }, Border).Column(GenUI.GapTiny).Size(240f, 140f).P(1f).OverflowYScroll();
                r.Text($"Last click: {_event}", HintStyle);
            });
        Section(page, "Nested", "A popover opened from inside one. Esc and clicks in the first close the second only.",
            r => r.Popover((t, popover) => t.Button("Save", onClick: _ => popover.Toggle()), (p, popover) =>
            {
                p.Button("Save pawn", variant: ComponentVariant.Ghost, onClick: _ =>
                {
                    Click("Save pawn");
                    popover.Close();
                });
                p.Popover(
                    (t, export) => t.Button("Export ›", variant: ComponentVariant.Ghost, onClick: _ => export.Toggle()),
                    (inner, export) =>
                    {
                        inner.Button("As XML", variant: ComponentVariant.Ghost, onClick: _ =>
                        {
                            Click("Export as XML");
                            export.CloseAll();
                        });
                        inner.Checkbox(_hints, v => _hints = v);
                    }, PopoverSide.Right);
            }, width: 160f));
        Section(page, "Long content", "Higher than the room there is, so it scrolls inside.", r =>
            r.Popover((t, popover) => t.Button("200 items", onClick: _ => popover.Toggle()), (p, popover) =>
            {
                foreach (var item in _listItems)
                    p.Button(item, variant: ComponentVariant.Ghost, onClick: _ =>
                    {
                        Click(item);
                        popover.Close();
                    }, id: item).FlexNone();
            }, width: 200f));
    }

    private void SelectMenuTab(UIBranch page)
    {
        Section(page, "Many items",
            "Type to search; Up, Down and Enter pick without the mouse. Only the rows in view are built.", r =>
            {
                r.SelectMenu(_listItems, _selectedItem, item => item, item => _selectedItem = item,
                    style: Box().W(220f));
                r.Text($"Selected: {_selectedItem ?? "nothing"}", HintStyle);
            });
        Section(page, "Icons and disabled items", "A disabled item says why on hover.", r =>
            r.SelectMenu(Swatches, _selectedColor, color => $"#{ColorUtility.ToHtmlStringRGB(color)}",
                color => _selectedColor = color, icon: _ => BaseContent.WhiteTex, iconColor: color => color,
                disabledReason: color => color == Swatches[2] ? "Out of paint" : null, style: Box().W(220f)));
        Section(page, "Disabled", "", r =>
            r.SelectMenu(_listItems, _listItems[0], item => item, _ => { }, disabled: true, style: Box().W(220f)));
    }

    private List<MenuItem> DemoMenu()
    {
        return
        [
            new MenuItem("Save")
            {
                Children =
                [
                    new MenuItem("Save pawn", () => Click("Save pawn")),
                    new MenuItem("Save pawn as...", () => Click("Save pawn as")),
                    new MenuItem("Export")
                    {
                        Children =
                        [
                            new MenuItem("As XML", () => Click("Export as XML")),
                            new MenuItem("As text", () => Click("Export as text")),
                            MenuItem.Separator,
                            MenuItem.Checkbox("Include hints", () => _hints, v => _hints = v)
                        ]
                    }
                ]
            },
            new MenuItem("Load")
            {
                Children =
                [
                    new MenuItem("Load pawn", () => Click("Load pawn")),
                    new MenuItem("Load from clipboard", () => Click("Load from clipboard"))
                        { DisabledReason = "The clipboard is empty" }
                ]
            },
            MenuItem.Separator,
            MenuItem.Header("Other"),
            new MenuItem("Settings", () => Click("Settings")) { Icon = TexButton.CategorizedResourceReadout }
        ];
    }

    private void StylingTab(UIBranch page)
    {
        Section(page, "On the node", "The builder methods work on what Div and the components return.", r =>
        {
            for (var i = 1; i <= 3; i++)
                r.Div(box => box.Text($"Box {i}")).Size(40f + 30f * i, 30f).Row().ItemsCenter().JustifyCenter()
                    .Background(PanelColor);
        });
        Section(page, "Inherited text", "Font, color, anchor and wrapping pass down until a node sets its own.", r =>
            r.Div(parent =>
            {
                parent.Text("Inherits both");
                parent.Text("Own color").TextColor(Color.white);
                parent.Div(child => child.Text("A grandchild inherits too"));
                parent.Text("Own font").Font(GameFont.Small);
            }).Column().Font(GameFont.Tiny).TextColor(Swatches[3]));
        Section(page, "A shared style", "Changing a node leaves the style it was given as it was.", r =>
        {
            r.Text("Shared style", BoxedTextStyle);
            r.Text("Same style, wider and centered", BoxedTextStyle).W(300f).Anchor(TextAnchor.UpperCenter)
                .Background(PanelColor);
        });
    }

    private void LayersTab(UIBranch page)
    {
        Section(page, "Hidden overflow", "The box is 160 by 30: what sticks out is neither drawn nor clickable.", r =>
        {
            r.Div(box =>
            {
                for (var i = 1; i <= 3; i++)
                    box.Button($"Row {i}", onClick: _ => Click("a clipped row"), id: $"row{i}").FlexNone();
            }, Border).Column().Size(160f, 30f).OverflowHidden();
            r.Text($"Last click: {_event}", HintStyle);
        });
        Section(page, "Overlay",
            "The popover belongs to a box that clips, and still shows over what follows it, keeping the mouse from it.",
            r => r.Div(box => box.Div(anchor =>
            {
                anchor.Button(_popover ? "Close popover" : "Open popover", onClick: _ => _popover = !_popover);
                if (!_popover) return;

                anchor.Div(popover =>
                    {
                        popover.Text("Pick a color").Font(GameFont.Tiny);
                        popover.Div(swatches =>
                        {
                            for (var i = 0; i < Swatches.Length; i++)
                            {
                                var color = Swatches[i];
                                swatches.Div(id: $"swatch{i}").Size(24f, 24f).Background(color)
                                    .OnHover(Border)
                                    .OnClick(_ =>
                                    {
                                        _swatch = color;
                                        _popover = false;
                                    });
                            }
                        }).Row(GenUI.GapTiny);
                        popover.LabeledSlider("Scale", _scale, v => _scale = v, 32, 128, 4);
                    }, Border).Overlay().Absolute().Top(UIUtility.ButtonHeight + GenUI.GapTiny)
                    .Left(0f).Column(GenUI.GapTiny).W(320f).P(GenUI.GapSmall)
                    .Background(ProfilerGui.WindowBackground);
            }), Border).Size(200f, UIUtility.ButtonHeight + 2f).P(1f).OverflowHidden());
        Section(page, "Overlay in a scroll view",
            "A row's menu reaches past the edges of the view and moves with its row. It adds to how far the view " +
            "scrolls, and is not drawn while its row is scrolled out of sight.", r =>
            {
                r.Div(view =>
                {
                    for (var i = 0; i < 10; i++)
                    {
                        var index = i;
                        view.Div(row =>
                            {
                                row.Button(_menuRow == index ? "Close menu" : $"Row {index + 1}",
                                    onClick: _ => _menuRow = _menuRow == index ? -1 : index);
                                if (_menuRow != index) return;

                                row.Div(menu =>
                                    {
                                        menu.Text($"Menu of row {index + 1}").Font(GameFont.Tiny);
                                        for (var option = 1; option <= 3; option++)
                                        {
                                            var picked = $"row {index + 1}, option {option}";
                                            menu.Button($"Option {option}", variant: ComponentVariant.Ghost,
                                                onClick: _ =>
                                                {
                                                    Click(picked);
                                                    _menuRow = -1;
                                                }, id: $"option{option}");
                                        }
                                    }, Border).Overlay().Absolute().Top(UIUtility.ButtonHeight).Left(130f)
                                    .Column(GenUI.GapTiny).W(200f).P(GenUI.GapSmall)
                                    .Background(ProfilerGui.WindowBackground);
                            }, id: $"menuRow{index}").FlexNone();
                    }
                }, Border).Column(GenUI.GapTiny).Size(240f, 110f).P(1f).OverflowYScroll();
                r.Text($"Last click: {_event}", HintStyle);
            });
        Section(page, "Underneath", "Not reachable where a popover covers it.", r =>
        {
            r.Div().Size(40f, 40f).Background(_swatch);
            r.Button("A button below", onClick: _ => Click("the button below"));
            for (var i = 0; i < 4; i++)
                r.Button($"Another {i + 1}", onClick: _ => Click("another button"), id: $"under{i}");
        });
    }

    private void Click(string what)
    {
        _clicks++;
        _event = what;
    }

    public override void PostClose()
    {
        base.PostClose();
        _tree.Dispose();
    }

    internal enum Tab
    {
        Text,
        Button,
        Icon,
        Input,
        InputNumber,
        Collapsible,
        List,
        Table,
        Checkbox,
        Slider,
        FormField,
        Tabs,
        HorizontalList,
        Panels,
        Menus,
        Popover,
        SelectMenu,
        Styling,
        Layers
    }

    private sealed record Person(string Name, int Age, string Job);
}