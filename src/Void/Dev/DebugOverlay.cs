using System.Reflection;
using System.Text;
using LudeonTK;
using UnityEngine;
using Verse;
using Void.Native;
using static Void.Native.NativeMethods;

namespace Void.Dev;

/// <summary>
///     What <see cref="VoidSettings.drawDebug" /> shows over a tree: an outline around every node that is drawn,
///     coloured by what the node does, and a box with what is known about the node under the mouse.
///     <para>
///         The tree notes each node as it draws it, and the overlay is painted once the whole tree is, so nothing in the
///         tree covers it. A tree only makes one while the setting is on.
///     </para>
/// </summary>
internal sealed class DebugOverlay
{
    private const int MaxValueLength = 80;

    private static readonly Color PlainColor = new(1f, 0.3f, 0.3f, 0.45f);
    private static readonly Color InputColor = new(0.2f, 0.9f, 1f, 0.8f);
    private static readonly Color ClipColor = new(1f, 0.85f, 0.2f, 0.8f);
    private static readonly Color ScrollColor = new(0.3f, 1f, 0.3f, 0.8f);
    private static readonly Color LayerColor = new(1f, 0.35f, 1f, 0.9f);
    private static readonly Color HoverFill = new(0.35f, 0.6f, 1f, 0.2f);

    private static readonly Color NameColor = new(1f, 0.82f, 0.45f);
    private static readonly Color HeadingColor = new(0.55f, 0.75f, 1f);
    private static readonly Color LabelColor = new(0.65f, 0.72f, 0.82f);
    private static readonly Color DimColor = new(0.55f, 0.55f, 0.55f);

    private static PropertyInfo[]? _styleProperties;

    /// <summary>The nodes drawn, in the order they were, so a later one is on top of an earlier one.</summary>
    private readonly List<Drawn> _drawn = [];

    [DebugAction("Void", "Toggle debug boxes", allowedGameStates = AllowedGameStates.Invalid)]
    public static void Toggle()
    {
        VoidMod.Settings.drawDebug = !VoidMod.Settings.drawDebug;
    }

    public void Begin()
    {
        _drawn.Clear();
    }

    /// <summary>Notes that a node was drawn. Both rects are where the tree is drawn, not in a scroll view or clip.</summary>
    /// <param name="visible">The part of the window the node can be seen in.</param>
    public void Add(int node, Rect rect, Rect visible)
    {
        _drawn.Add(new Drawn(node, rect, visible));
    }

    /// <returns>The index of the topmost node that can be seen at <paramref name="position" />, or -1.</returns>
    public int NodeAt(Vector2 position)
    {
        for (var k = _drawn.Count - 1; k >= 0; k--)
            if (_drawn[k].Rect.Contains(position) && _drawn[k].Visible.Contains(position))
                return _drawn[k].Node;
        return -1;
    }

    public void Paint(UITree tree)
    {
        // Not over a window that something else is on top of at the mouse.
        var hovered = Mouse.IsInputBlockedNow ? -1 : NodeAt(Event.current.mousePosition);
        var found = default(Drawn);

        foreach (var drawn in _drawn)
        {
            if (drawn.Node == hovered) found = drawn;
            else Outline(drawn.Rect, drawn.Visible, ColorOf(tree.Frame, drawn.Node));
        }

        if (hovered < 0) return;

        // Last, so no other outline runs over it.
        var shown = Intersect(found.Rect, found.Visible);
        Widgets.DrawBoxSolid(shown, HoverFill);
        Outline(found.Rect, found.Visible, Color.white);

        var tip = new TipSignal(Describe(tree, hovered, found.Rect), HashCode.Combine(nameof(DebugOverlay), tree.Id))
        {
            delay = 0f
        };
        TooltipHandler.TipRegion(shown, tip);
    }

    /// <summary>
    ///     Everything the info box says about a node, as rich text: what and where it is, then what it does, what it is
    ///     in and how it is styled, each apart from the others.
    /// </summary>
    public static string Describe(UITree tree, int index, Rect rect)
    {
        var frame = tree.Frame;
        var key = frame.Records[index].key;
        var layout = frame.Layouts[index];
        var text = new StringBuilder();

        text.AppendLine($"<b>{Name(tree, key).Colorize(NameColor)}</b>");
        text.AppendLine(
            $"<b>{rect.width:0.#} x {rect.height:0.#}</b> {$"at ({rect.x:0.#}, {rect.y:0.#})".Colorize(DimColor)}");
        text.AppendLine(
            ($"node {index} of {frame.Count}, key {key} (gen {tree.Nodes.Generation(key)}), " +
             $"{frame.Records[index].subtree_end - index - 1} inside").Colorize(DimColor));

        text.AppendLine();
        var look = frame.Text[index];
        Field(text, "text",
            $"{look.Font}, {look.Anchor}, {(look.Wrap ? "wraps" : "no wrap")}, {Format(look.Color)}");

        switch (frame.Contents[index].Value)
        {
            case string shown:
                Field(text, "shows", $"\"{Shorten(shown)}\"");
                break;
            case Texture texture:
                Field(text, "shows", $"texture {texture.name}");
                break;
        }

        if (frame.Contexts[index]?.text is { } measured) Field(text, "measures", $"\"{Shorten(measured)}\"");

        // In the colours the outlines have.
        var input = frame.Inputs[index].Flags;
        if (input != Interact.None)
            Field(text, "input", input.ToString().Colorize(
                (input & (Interact.Overlay | Interact.Occlude)) != 0 ? Opaque(LayerColor) : Opaque(InputColor)));
        if (frame.Draws[index] != null) Field(text, "draw", "has a callback");

        if ((layout.flags & (NODE_SCROLL_X | NODE_SCROLL_Y)) != 0)
            Field(text, "scrolls",
                $"content {layout.content_width:0.#} x {layout.content_height:0.#}".Colorize(Opaque(ScrollColor)));
        if ((layout.flags & (NODE_CLIP_X | NODE_CLIP_Y)) != 0)
            Field(text, "clips", "yes".Colorize(Opaque(ClipColor)));

        var states = tree.Nodes.StateNames(key).ToList();
        if (states.Count > 0) Field(text, "state", string.Join(", ", states));

        // The nodes whose subtree this one is in, outermost first. The root says nothing, so it is left out.
        var parents = new List<string>();
        for (var i = 1; i < index; i++)
            if (frame.Records[i].subtree_end > index)
                parents.Add(Name(tree, frame.Records[i].key));
        if (parents.Count > 0)
        {
            text.AppendLine();
            Heading(text, "in");
            text.AppendLine(string.Join(" > ".Colorize(DimColor), parents));
        }

        if (frame.Styles[index] is { } style)
        {
            _styleProperties ??= typeof(Style).GetProperties(BindingFlags.Instance | BindingFlags.Public);
            text.AppendLine();
            Heading(text, "style");
            foreach (var property in _styleProperties)
                if (property.GetValue(style) is { } value)
                {
                    text.Append("  ");
                    Field(text, property.Name, Format(value));
                }
        }

        return text.ToString();
    }

    private static void Heading(StringBuilder text, string title)
    {
        text.AppendLine($"<b>{title.Colorize(HeadingColor)}</b>");
    }

    private static void Field(StringBuilder text, string label, string value)
    {
        text.AppendLine($"{$"{label}:".Colorize(LabelColor)} {value}");
    }

    private static Color Opaque(Color color)
    {
        return color with { a = 1f };
    }

    /// <summary>A node's id, or the file and line it was made at, and which one it is of several made there.</summary>
    private static string Name(UITree tree, ulong key)
    {
        if (key == NodeTable.Root) return "root";

        var path = tree.Nodes.PathOf(key);
        var name = path.Sibling.Name;

        // A call site is "full/path/File.cs_12", also inside an id that a component made from one.
        var file = name.IndexOf(".cs_", StringComparison.Ordinal);
        if (file >= 0)
        {
            var start = name.LastIndexOfAny(['/', '\\'], file) + 1;
            name = $"{name[start..file]}.cs:{name[(file + 4)..]}";
        }

        return path.Occurrence == 0 ? name : $"{name} #{path.Occurrence + 1}";
    }

    private static string Format(object value)
    {
        return value switch
        {
            TaffyDimension d => d.Unit switch
            {
                TaffyUnit.Length => $"{d.value:0.##}px",
                TaffyUnit.Percent => $"{d.value * 100f:0.##}%",
                TaffyUnit.Fr => $"{d.value:0.##}fr",
                TaffyUnit.None => "-",
                _ => d.Unit.ToString()
            },
            TaffyEdges e => $"{Format(e.Top)} {Format(e.Right)} {Format(e.Bottom)} {Format(e.Left)}",
            TaffyAxes a => $"{Format(a.Width)} {Format(a.Height)}",
            TaffyGridPlacement p => $"start {p.start}, end {p.end}, span {p.span}",
            TaffyTrackSizingFunction t => (t.repeat switch { 1 => "auto-fill ", 2 => "auto-fit ", _ => "" }) +
                                          $"({Format(t.min)}, {Format(t.max)})",
            TaffyTrackSizingFunction[] tracks => string.Join(" ", tracks.Select(t => Format(t))),
            Color c => $"#{ColorUtility.ToHtmlStringRGBA(c)}".Colorize(Opaque(c)),
            _ => value.ToString() ?? ""
        };
    }

    private static string Shorten(string value)
    {
        value = value.StripTags().Replace('\n', ' ');
        return value.Length <= MaxValueLength ? value : $"{value[..MaxValueLength]}...";
    }

    private static Color ColorOf(FrameBuffer frame, int node)
    {
        var flags = frame.Inputs[node].Flags;
        var layout = frame.Layouts[node].flags;
        if ((flags & (Interact.Overlay | Interact.Occlude)) != 0) return LayerColor;
        if ((layout & (NODE_SCROLL_X | NODE_SCROLL_Y)) != 0) return ScrollColor;
        if ((layout & (NODE_CLIP_X | NODE_CLIP_Y)) != 0) return ClipColor;
        return flags != Interact.None ? InputColor : PlainColor;
    }

    // Edge by edge, each cut off by itself: a box that is half out of sight gets no edge where it is cut.
    private static void Outline(Rect rect, Rect visible, Color color)
    {
        Edge(new Rect(rect.x, rect.y, rect.width, 1f), visible, color);
        Edge(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), visible, color);
        Edge(new Rect(rect.x, rect.y + 1f, 1f, rect.height - 2f), visible, color);
        Edge(new Rect(rect.xMax - 1f, rect.y + 1f, 1f, rect.height - 2f), visible, color);
    }

    private static void Edge(Rect edge, Rect visible, Color color)
    {
        var shown = Intersect(edge, visible);
        if (shown.width > 0f && shown.height > 0f) Widgets.DrawBoxSolid(shown, color);
    }

    private static Rect Intersect(Rect a, Rect b)
    {
        var x = Mathf.Max(a.xMin, b.xMin);
        var y = Mathf.Max(a.yMin, b.yMin);
        return Rect.MinMaxRect(x, y, Mathf.Max(x, Mathf.Min(a.xMax, b.xMax)), Mathf.Max(y, Mathf.Min(a.yMax, b.yMax)));
    }

    private readonly record struct Drawn(int Node, Rect Rect, Rect Visible);
}
