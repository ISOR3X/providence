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
///     The editor's object tree: the game and everything reachable from it through <see cref="CrumbInfo.Groups" />.
///     Objects and their groups fold open and closed; clicking an object navigates to it. The tree is flattened into
///     rows every frame and drawn as a virtualised list, so a large group (world pawns) only builds the rows in view.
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

    /// <summary>Deep enough for game › map › pawn › inventory › item, and a guard against cycles.</summary>
    private const int MaxDepth = 8;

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
        Column(GenUI.GapTiny).Width(width).FlexNone().MinHeight(0f));

    /// <summary>Per object, which of its folds are open: "" for the object itself, otherwise a group's label.</summary>
    private readonly ConditionalWeakTable<object, HashSet<string>> _open = new();

    private readonly List<Row> _rows = [];

    /// <summary>The target the tree was last opened up to, so it reveals each new target once and then lets go.</summary>
    private object? _revealed;

    private string _search = "";

    /// <summary>The panel's width, dragged with the splitter on its right.</summary>
    private float _width = DefaultWidth;

    public void Draw(UIBranch b, object root, object current, Action<object> navigate)
    {
        if (!ReferenceEquals(_revealed, current))
        {
            _revealed = current;
            Reveal(root, current);
        }

        _rows.Clear();
        var query = _search.Trim();
        Walk(root, 0, query.Length > 0 ? query : null);

        b.Div(b2 =>
        {
            b2.Input(_search, v => _search = v, placeholder: "Search", size: ComponentSize.Small);
            b2.List(_rows, DrawRow, RowHeight,
                rowDraw: (row, _) => rect => DrawRowBackground(rect, row, current, navigate), style: ListStyle);
        }, style: RootStyles.Get(Mathf.RoundToInt(_width)));

        b.Splitter(_width, w => _width = w, MinWidth, MaxWidth);
    }

    private static void DrawRow(UIBranch b, Row row)
    {
        b.Div(b2 =>
        {
            if (row.Expandable)
                b2.Div(draw: r => GUI.DrawTexture(r, row.Open ? TexButton.Collapse : TexButton.Reveal),
                    style: SlotStyle);
            else
                b2.Div(style: SlotStyle);

            if (row.Group != null)
            {
                b2.Text($"{row.Group} ({row.Count})", GroupLabelStyle);
                return;
            }

            var o = row.Object!;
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

    /// <summary>
    ///     Hover, selection and clicks for a whole row. The fold arrow is not a button of its own (the row's button would
    ///     take the click first): a click on the arrow folds, anywhere else on an object navigates, and anywhere on a
    ///     group folds.
    /// </summary>
    private void DrawRowBackground(Rect rect, Row row, object current, Action<object> navigate)
    {
        if (row.Group == null && ReferenceEquals(row.Object, current)) Widgets.DrawHighlightSelected(rect);
        Widgets.DrawHighlightIfMouseover(rect);
        if (!Widgets.ButtonInvisible(rect)) return;

        var arrowEnd = rect.x + row.Depth * Indent + GenUI.GapTiny + ArrowSize;
        var onArrow = Event.current.mousePosition.x < arrowEnd;
        if (row.Expandable && (row.Group != null || onArrow))
        {
            (row.Open ? SoundDefOf.TabClose : SoundDefOf.TabOpen).PlayOneShotOnCamera();
            SetOpen(row.Owner, row.Group ?? "", !row.Open);
        }
        else if (row.Object != null && !ReferenceEquals(row.Object, current))
        {
            SoundDefOf.Click.PlayOneShotOnCamera();
            navigate(row.Object);
        }
    }

    /// <summary>
    ///     Adds the rows for <paramref name="o" /> and whatever is open under it. While searching, everything is open
    ///     and only the matches are kept, with the objects and groups on the way to them.
    /// </summary>
    /// <returns>Whether anything was kept; always true while not searching.</returns>
    private bool Walk(object o, int depth, string? query)
    {
        var start = _rows.Count;
        var groups = depth < MaxDepth ? CrumbInfo.Groups(o).ToList() : [];
        var open = query != null || IsOpen(o, "");
        _rows.Add(new Row(depth, o, o, null, 0, groups.Count > 0, open));

        var self = query != null && CrumbInfo.Label(o).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        var any = false;
        if (open)
            foreach (var (label, items) in groups)
            {
                var groupOpen = query != null || IsOpen(o, label);
                var groupStart = _rows.Count;
                // A closed group still shows how many it holds, so its items are counted either way.
                var list = items().ToList();
                _rows.Add(new Row(depth + 1, o, null, label, list.Count, list.Count > 0, groupOpen));
                if (!groupOpen) continue;

                var kept = false;
                foreach (var child in list) kept |= Walk(child, depth + 2, query);

                if (query != null && !kept) _rows.RemoveRange(groupStart, _rows.Count - groupStart);
                any |= kept;
            }

        if (query == null || self || any) return true;
        _rows.RemoveRange(start, _rows.Count - start);
        return false;
    }

    /// <summary>
    ///     Opens the folds on the way from <paramref name="root" /> to <paramref name="target" />, so the target's row is
    ///     in the tree. Things the tree does not reach (a chair on a map) are left alone.
    /// </summary>
    private void Reveal(object root, object target)
    {
        var path = CrumbInfo.Ancestry(target).Reverse().Append(target).ToList();
        if (!ReferenceEquals(path[0], root)) return;

        for (var i = 0; i < path.Count - 1; i++)
        {
            var parent = path[i];
            var child = path[i + 1];
            foreach (var (label, items) in CrumbInfo.Groups(parent))
            {
                if (!items().Contains(child)) continue;
                SetOpen(parent, "", true);
                SetOpen(parent, label, true);
                break;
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

    /// <param name="Owner">The object the row belongs to: itself, or for a group the object it groups under.</param>
    /// <param name="Object">The object shown, or null for a group row.</param>
    private readonly record struct Row(
        int Depth,
        object Owner,
        object? Object,
        string? Group,
        int Count,
        bool Expandable,
        bool Open);
}
