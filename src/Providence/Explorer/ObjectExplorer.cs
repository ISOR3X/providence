using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     The editor's object tree: the game and everything reachable from it through <see cref="ExplorerGroup.For" />.
///     Objects and groups fold open and closed; clicking an object navigates to it. The tree is flattened into rows
///     every frame and drawn as a virtualised list, so a large group only builds the rows in view.
/// </summary>
internal sealed class ObjectExplorer
{
    private const float DefaultWidth = 200f;
    private const float MinWidth = 140f;
    private const float MaxWidth = 480f;
    private const float RowHeight = 24f;
    private const float Indent = 6f;
    private const float ArrowSize = 16f;
    private const float IconSize = 20f;

    /// <summary>Deep enough for game › map › kind › def › thing, and a guard against cycles.</summary>
    private const int MaxDepth = 10;

    /// <summary>
    ///     A search walks everything, every plant on every map included, so its rows are kept and only redone when the
    ///     query changes or this many frames have passed.
    /// </summary>
    private const int SearchRefreshFrames = 60;

    private static readonly StyleCache<int> RowStyles = new(depth =>
        Row(GenUI.GapTiny).ItemsCenter().HeightFull().WidthFull().PadLeft(depth * Indent + GenUI.GapTiny));

    private static readonly Style SlotStyle = Box().Size(ArrowSize, ArrowSize).Shrink(0f);
    private static readonly Style IconStyle = Box().Size(IconSize, IconSize).Shrink(0f);
    private static readonly Style LabelStyle = Box().NoWrap().Anchor(TextAnchor.MiddleLeft).Flex1().MinWidth(0f);

    private static readonly Style GroupLabelStyle = Box().NoWrap().Anchor(TextAnchor.MiddleLeft).Flex1().MinWidth(0f)
        .TextColor(ColoredText.SubtleGrayColor);

    private static readonly Style ListStyle = Box().Height(Dimension.Auto()).Flex1().MinHeight(0f);

    // Keyed on whole pixels: every width dragged through registers a style, and styles are never freed.
    private static readonly StyleCache<int> RootStyles = new(width =>
        Column(GenUI.GapTiny).Width(width).FlexNone().MinHeight(0f).Padding(GenUI.GapTiny));

    private static readonly Style ToolbarStyle = Row(GenUI.GapTiny).ItemsCenter().WidthFull().FlexNone();
    private static readonly Style SearchStyle = Box().Flex1().MinWidth(0f);
    private static readonly Style ToolbarButtonStyle = Box().Flex1().MinWidth(0f);

    /// <summary>The filter menu's options, in the order shown.</summary>
    private static readonly (ExplorerFilter filter, string label)[] Filters =
    [
        (ExplorerFilter.Pawns, "Pawns"),
        (ExplorerFilter.Animals, "Animals"),
        (ExplorerFilter.Mechanoids, "Mechanoids"),
        (ExplorerFilter.Buildings, "Buildings"),
        (ExplorerFilter.Items, "Items"),
        (ExplorerFilter.Plants, "Plants"),
        (ExplorerFilter.Corpses, "Corpses"),
        (ExplorerFilter.Filth, "Filth"),
        (ExplorerFilter.OtherThings, "Other things"),
        (ExplorerFilter.Factions, "Factions"),
        (ExplorerFilter.WorldPawns, "World pawns")
    ];

    /// <summary>The filters whose groups are shown; all of them to begin with.</summary>
    private readonly HashSet<ExplorerFilter> _shown = [ExplorerFilter.Pawns, ExplorerFilter.Animals, ExplorerFilter.Mechanoids, ExplorerFilter.Factions, ExplorerFilter.WorldPawns];

    /// <summary>
    ///     Per object, which of its folds are open: "" for the object itself, otherwise the <see cref="ExplorerGroup.Id" />
    ///     of a group under it.
    /// </summary>
    private ConditionalWeakTable<object, HashSet<string>> _open = new();

    private readonly List<Row> _rows = [];

    /// <summary>The target the tree was last opened up to, so it reveals each new target once and then lets go.</summary>
    private object? _revealed;

    private string _search = "";

    /// <summary>The query <see cref="_rows" /> were last searched for, and when; null when they are the plain tree.</summary>
    private (string query, int frame)? _searched;

    /// <summary>The panel's width, dragged with the splitter on its right.</summary>
    private float _width = DefaultWidth;

    public void Draw(UIBranch b, object root, object current, Action<object> navigate)
    {
        if (!ReferenceEquals(_revealed, current))
        {
            _revealed = current;
            Reveal(root, current);
        }

        var query = _search.Trim();
        if (query.Length == 0)
        {
            _searched = null;
            _rows.Clear();
            Walk(root, 0, null);
        }
        else if (_searched is not { } s || s.query != query || Time.frameCount - s.frame >= SearchRefreshFrames)
        {
            _searched = (query, Time.frameCount);
            _rows.Clear();
            Walk(root, 0, query);
        }

        b.Div(b2 =>
        {
            b2.Div(bar =>
            {
                bar.Input(_search, v => _search = v, placeholder: "Search", size: ComponentSize.Small,
                    style: SearchStyle);
                bar.Button(icon: TexButton.CategorizedResourceReadout, onClick: _ => OpenFilterMenu(),
                    onHover: r => TooltipHandler.TipRegion(r, "Filter"), variant: ComponentVariant.Soft,
                    size: ComponentSize.Small);
            }, style: ToolbarStyle);
            b2.Div(bar =>
            {
                bar.Button("Expand all", onClick: _ => ExpandAll(root), variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, style: ToolbarButtonStyle);
                bar.Button("Collapse all", onClick: _ => CollapseAll(), variant: ComponentVariant.Soft,
                    size: ComponentSize.Small, style: ToolbarButtonStyle);
            }, style: ToolbarStyle);
            b2.List(_rows, DrawRow, RowHeight,
                drawRow: (rect, row, _) => PaintRow(rect, row, current),
                onRowClick: (_, row, _) => ClickRow(row, current, navigate), style: ListStyle);
        }, style: RootStyles.Get(Mathf.RoundToInt(_width)));

        b.Splitter(_width, w => _width = w, MinWidth, MaxWidth);
    }

    private void OpenFilterMenu()
    {
        List<FloatMenuOption> options = [];
        foreach (var (filter, label) in Filters)
            options.Add(new FloatMenuOptionToggle(label, () => _shown.Contains(filter), on =>
            {
                if (on) _shown.Add(filter);
                else _shown.Remove(filter);
                // A search keeps its rows for a while; redo it now, so the change shows at once.
                _searched = null;
            }));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private bool Shown(ExplorerGroup g)
    {
        return g.Filter is not { } filter || _shown.Contains(filter);
    }

    /// <summary>
    ///     Opens everything the filters show, except the per-def groups (Buildings › Wall): those hold the things
    ///     themselves, and opening every one would list each plant and wall on the map.
    /// </summary>
    private void ExpandAll(object root)
    {
        Expand(root, 0);
        _searched = null;
    }

    private void Expand(object node, int depth)
    {
        if (depth >= MaxDepth) return;
        if (node is ExplorerGroup g)
        {
            if (g.Icon != null || !Shown(g) || g.Count() == 0) return;
            SetOpen(g.Owner, g.Id, true);
            foreach (var child in g.Items()) Expand(child, depth + 1);
        }
        else
        {
            var any = false;
            foreach (var group in ExplorerGroup.For(node))
            {
                if (!Shown(group) || group.Count() == 0) continue;
                any = true;
                Expand(group, depth + 1);
            }

            if (any) SetOpen(node, "", true);
        }
    }

    private void CollapseAll()
    {
        // ConditionalWeakTable.Clear is missing from the Mono RimWorld runs on, so start a new table instead.
        _open = new ConditionalWeakTable<object, HashSet<string>>();
        _searched = null;
    }

    private void DrawRow(UIBranch b, Row row)
    {
        b.Div(b2 =>
        {
            if (row.Expandable)
            {
                var arrow = b2.Div(draw: r => GUI.DrawTexture(r, row.Open ? TexButton.Collapse : TexButton.Reveal),
                    style: SlotStyle);
                // The arrow of an object folds it; a click anywhere else on the row navigates (a group folds anywhere).
                if (row.Node is not ExplorerGroup)
                    arrow.OnClick(_ =>
                    {
                        (row.Open ? SoundDefOf.TabClose : SoundDefOf.TabOpen).PlayOneShotOnCamera();
                        SetOpen(row.Node, "", !row.Open);
                    });
            }
            else
                b2.Div(style: SlotStyle);

            if (row.Node is ExplorerGroup g)
            {
                if (g.Icon is { } def) b2.Div(draw: r => Widgets.DefIcon(r, def), style: IconStyle);
                b2.Text(g.Label, GroupLabelStyle);
                return;
            }

            var o = row.Node;
            if (o is Thing thing)
            {
                b2.Div(draw: r => Widgets.ThingIcon(r, thing), style: IconStyle);
            }
            else
            {
                var (icon, color) = CrumbInfo.Icon(o, IconSize);
                if (icon != null)
                    b2.Div(draw: r =>
                    {
                        using (new GUIColor(color)) GUI.DrawTexture(r, icon);
                    }, style: IconStyle);
            }

            b2.Text(CrumbInfo.Label(o), LabelStyle);
        }, style: RowStyles.Get(row.Depth));
    }

    /// <summary>Hover and selection for a whole row.</summary>
    private static void PaintRow(Rect rect, Row row, object current)
    {
        if (row.Node is not ExplorerGroup && ReferenceEquals(row.Node, current)) Widgets.DrawHighlightSelected(rect);
        Widgets.DrawHighlightIfMouseover(rect);
        MouseoverSounds.DoRegion(rect);
    }

    /// <summary>
    ///     A click on a row: a group folds, an object navigates. The fold arrow of an object is a node of its own, which
    ///     takes its clicks first.
    /// </summary>
    private void ClickRow(Row row, object current, Action<object> navigate)
    {
        var group = row.Node as ExplorerGroup;
        if (group != null)
        {
            if (!row.Expandable) return;
            (row.Open ? SoundDefOf.TabClose : SoundDefOf.TabOpen).PlayOneShotOnCamera();
            SetOpen(group.Owner, group.Id, !row.Open);
        }
        else if (!ReferenceEquals(row.Node, current))
        {
            SoundDefOf.Click.PlayOneShotOnCamera();
            navigate(row.Node);
        }
    }

    /// <summary>
    ///     Adds the row for <paramref name="node" /> (an object or a group) and whatever is open under it. While searching,
    ///     everything is open and only the matches are kept, with the objects and groups on the way to them.
    /// </summary>
    /// <returns>Whether anything was kept; always true while not searching, except for an empty group.</returns>
    private bool Walk(object node, int depth, string? query)
    {
        var start = _rows.Count;
        bool open;
        IEnumerable<object> children;

        if (node is ExplorerGroup g)
        {
            // Empty and filtered groups are left out altogether, which keeps the tree quiet. (A def group can be
            // empty for up to a second, until the index notices its last thing went.)
            if (!Shown(g) || g.Count() == 0) return false;
            open = query != null || IsOpen(g.Owner, g.Id);
            _rows.Add(new Row(depth, node, true, open));
            children = open && depth < MaxDepth ? g.Items() : [];
        }
        else
        {
            // Only whether any group would show, so an object with nothing under it shows no arrow.
            var expandable = depth < MaxDepth && ExplorerGroup.For(node).Any(sub => Shown(sub) && sub.Count() > 0);
            open = expandable && (query != null || IsOpen(node, ""));
            _rows.Add(new Row(depth, node, expandable, open));
            children = open ? ExplorerGroup.For(node) : [];
        }

        var any = false;
        foreach (var child in children) any |= Walk(child, depth + 1, query);

        if (query == null || any) return true;
        // Only a search needs the label, so the plain tree does not build one for every row it walks past.
        var label = node is ExplorerGroup group ? group.Label : CrumbInfo.Label(node);
        if (label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        _rows.RemoveRange(start, _rows.Count - start);
        return false;
    }

    /// <summary>
    ///     Opens the folds on the way from <paramref name="root" /> to <paramref name="target" />, so the target's row is
    ///     in the tree. Something no group holds (an item inside a grave) is left alone.
    /// </summary>
    private void Reveal(object root, object target)
    {
        var path = CrumbInfo.Ancestry(target).Reverse().Append(target).ToList();
        if (!ReferenceEquals(path[0], root)) return;

        for (var i = 0; i < path.Count - 1; i++)
        {
            var parent = path[i];
            var child = path[i + 1];
            var group = ExplorerGroup.For(parent).FirstOrDefault(g => g.Holds(child));
            if (group == null) return;

            SetOpen(parent, "", true);
            // Down through the groups inside it (kind › def) to the one the child is listed in.
            while (group != null)
            {
                SetOpen(group.Owner, group.Id, true);
                group = group.Items().OfType<ExplorerGroup>().FirstOrDefault(g => g.Holds(child));
            }
        }
    }

    private bool IsOpen(object o, string fold)
    {
        return _open.TryGetValue(o, out var set) && set.Contains(fold);
    }

    private void SetOpen(object o, string fold, bool open)
    {
        var set = _open.GetValue(o, _ => []);
        if (open) set.Add(fold);
        else set.Remove(fold);
    }

    /// <param name="Node">The object shown, or an <see cref="ExplorerGroup" />.</param>
    private readonly record struct Row(int Depth, object Node, bool Expandable, bool Open);
}
