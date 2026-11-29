using System.Text.RegularExpressions;
using LudeonTK;
using UnityEngine;
using Verse;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

namespace Void.Windows;

/// <summary>
///     One tab per component, each showing its variants and states side by side.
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

    private static readonly Style BoxedTextStyle = Box().Width(200f).Anchor(TextAnchor.UpperLeft);
    private static readonly Style NoWrapStyle = Box().Width(120f).NoWrap();
    private static readonly Style CenteredStyle = Box().Size(200f, 40f).Anchor(TextAnchor.MiddleCenter);
    private static readonly Style RightStyle = Box().Size(200f, 40f).Anchor(TextAnchor.MiddleRight);

    private static readonly Style ItemTextStyle = Box().Grow().Anchor(TextAnchor.MiddleLeft);
    private static readonly Style WideInputStyle = Box().Width(320f);
    private static readonly Style ListBoxStyle = Box().Width(320f);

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

    private static readonly Regex DigitsOnly = new(@"^\d*$");

    private readonly List<string> _listItems = Enumerable.Range(1, 200).Select(i => $"Item {i}").ToList();

    private readonly List<Person> _people =
    [
        new("Alice", 31, "Cook"), new("Bruno", 27, "Miner"), new("Chen", 45, "Doctor"),
        new("Dara", 19, "Hauler"), new("Eli", 38, "Crafter"), new("Farah", 52, "Researcher"),
        new("Gus", 23, "Hunter"), new("Hana", 34, "Builder"), new("Ivo", 41, "Warden"),
        new("Jun", 29, "Grower"), new("Kira", 36, "Artist"), new("Lev", 48, "Smith")
    ];

    private readonly UITree _tree = new();

    private int _clicks;
    private bool _collapseA = true;
    private bool _collapseB;
    private string _digits = "12345";
    private string _event = "nothing yet";
    private string _ghost = "Ghost input";
    private string _large = "Large";
    private int _lastPicked = -1;
    private string _limited = "max 8";
    private int _negative = -3;
    private int _number = 5;
    private int _numberFrozen = 10;
    private int _numberLarge = 42;
    private int _numberSmall = 7;
    private string _plain = "Some text";
    private readonly HashSet<Person> _selected = [];
    private string _small = "Small";
    private readonly ComponentTable.TableSortState<Person> _sort = new();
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

    public override void DoWindowContents(Rect inRect)
    {
        _tree.Build(b =>
        {
            b.Div(bar =>
            {
                foreach (var tab in Enum.GetValues(typeof(Tab)).Cast<Tab>())
                {
                    var t = tab;
                    bar.Button(t.ToString(), size: ComponentSize.Small,
                        variant: t == _tab ? ComponentVariant.Solid : ComponentVariant.Ghost,
                        onClick: _ => _tab = t, id: $"tab{t}");
                }
            }, style: Box().Flex().FlexWrap().Shrink(0f).Gap(GenUI.GapTiny));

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
                    }
                }, style: Column(GenUI.GapSmall).Flex1().MinHeight(0f).OverflowYAuto().PadY(GenUI.GapTiny)
                    .PadX(GenUI.GapSmall), id: $"page{_tab}");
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
        Section(page, "Color", "Style.color tints the text.", r => r.Text("Green text", ColoredStyle));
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
        Section(page, "Variants", "Solid has a background, Ghost only highlights on hover.", r =>
        {
            r.Button("Solid", onClick: _ => Click("Solid"));
            r.Button("Ghost", variant: ComponentVariant.Ghost, onClick: _ => Click("Ghost"));
            r.Button("Soft", variant: ComponentVariant.Soft, onClick: _ => Click("Soft"));
        });
        Section(page, "Colors", "Solid tints the background; both color the label.", r =>
        {
            foreach (var c in Enum.GetValues(typeof(ComponentColor)).Cast<ComponentColor>())
            {
                r.Button(c.ToString(), color: c, onClick: _ => Click($"Solid {c}"), id: $"solid{c}");
                r.Button(c.ToString(), color: c, variant: ComponentVariant.Ghost, onClick: _ => Click($"Ghost {c}"),
                    id: $"ghost{c}");
                r.Button(c.ToString(), color: c, variant: ComponentVariant.Soft, onClick: _ => Click($"Soft {c}"),
                    id: $"soft{c}");
            }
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
        page.Text($"Last click: {_event}   total clicks: {_clicks}", HintStyle);
    }

    private void IconTab(UIBranch page)
    {
        Section(page, "Sizes", "Small is 8 px, Default 18 px, Large is the game's small icon size.", r =>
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
        Section(page, "Row background", "rowNode paints zebra stripes behind the rows.", r =>
            r.List(_listItems.Take(6).ToList(), (row, item) => row.Text(item, ItemTextStyle), 24f,
                item => item, rowNode: (node, _, i) =>
                {
                    if (i % 2 == 1) node.Paint(Widgets.DrawLightHighlight);
                },
                style: ListBoxStyle, id: "zebra"));
    }

    private void TableTab(UIBranch page)
    {
        Section(page, "Sortable, multiple selection",
            "Click a header to cycle ascending, descending, off. Click rows to select them. " +
            "Uses the overload with options, which paints rows with TableRows; the selection is a plain set.", r =>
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
                }, ComponentTable.TableMaxRows(8), id: "table");
                r.Text($"Selected: {string.Join(", ", _selected.Select(p => p.Name).DefaultIfEmpty("none"))}",
                    HintStyle);
            });
        Section(page, "Simple overload", "Keeps its own sorting, as some of its columns can sort.", r =>
            r.Table(_people.Take(4).ToList(), Columns, id: "static"));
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

    private enum Tab
    {
        Text,
        Button,
        Icon,
        Input,
        InputNumber,
        Collapsible,
        List,
        Table
    }

    private sealed record Person(string Name, int Age, string Job);
}