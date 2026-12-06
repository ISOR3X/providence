using UnityEngine;
using Void.Native;

namespace Void;

public enum MouseButton
{
    Left = 0,
    Right = 1,
    Middle = 2
}

/// <summary>A click on a node: pressed and released on it.</summary>
/// <param name="Rect">The node's rect as its <c>draw</c> callback gets it: in the scroll view it is in, if any.</param>
/// <param name="ScreenRect">The node's rect in the window, where the mouse is.</param>
public readonly record struct ClickEvent(
    Rect Rect,
    Rect ScreenRect,
    MouseButton Button,
    EventModifiers Modifiers,
    int ClickCount)
{
    public bool Shift => (Modifiers & EventModifiers.Shift) != 0;
    public bool Control => (Modifiers & EventModifiers.Control) != 0;
    public bool Alt => (Modifiers & EventModifiers.Alt) != 0;
}

/// <summary>
///     A node as seen from C#: its key, which stays the same across frames as long as the node keeps its place.
///     Its handlers are set on it right after it is built, and are used by the frame it was built in:
///     <code>b.Div(...).OnClick(e => ...).Tooltip(() => "...")</code>
///     <para>
///         Mouse handlers go by where the nodes are on screen, not by what is drawn first. The nodes under the mouse
///         are worked out once per event, topmost (drawn last) first; a node that is <see cref="Occlude" />d hides
///         everything drawn before it.
///     </para>
/// </summary>
public readonly struct UINode : IStyleable
{
    private readonly UITree? _tree;
    private readonly int _index;
    private readonly int _build;

    internal UINode(ulong key, UITree tree, int index)
    {
        Key = key;
        _tree = tree;
        _index = index;
        _build = tree.BuildCount;
    }

    public ulong Key { get; }

    /// <summary>
    ///     State stored on this node, created with <paramref name="init" /> the first time and kept until the node
    ///     disappears. Every node has its own, also nodes built from the same call site. Like handlers, it can only be
    ///     reached while the frame the node belongs to is being built.
    /// </summary>
    public T UpsertState<T>(string key, Func<T> init) where T : class
    {
        return Tree.Nodes.Upsert(Key, key, init, true);
    }

    /// <summary>
    ///     How the node's text looks, inherited from its parents where it says nothing itself. It is worked out when the
    ///     build is over, so it is for <c>draw</c> callbacks: while building it is not there yet.
    /// </summary>
    /// <exception cref="InvalidOperationException">The node's frame is still being built, or has been replaced.</exception>
    public TextStyle TextStyle => Built.Frame.Text[_index];

    /// <summary>The node's own style, nothing inherited. Read like <see cref="TextStyle" />.</summary>
    internal Style? Style => Built.Frame.Styles[_index];

    /// <summary>
    ///     The style that changes made to this node go into: a copy of the style it was built with, so a shared one is
    ///     left as it was. It is what the <see cref="StyleBuilder" /> methods use on a node:
    ///     <code>b.Div(...).Row(GenUI.GapTiny).Flex1()</code>
    ///     <para>
    ///         Changes apply to layout and text, also of the node's children, who inherit it. A component that reads its
    ///         <c>style</c> argument while building (a <c>List</c> its height, a <c>Table</c> whether it fills) does not
    ///         see them: pass those as <c>style</c>.
    ///     </para>
    /// </summary>
    public Style EditStyle()
    {
        var tree = Tree;
        ref var style = ref tree.Frame.Styles[_index];
        var own = tree.Nodes.OwnStyle(Key);
        if (ReferenceEquals(style, own)) return own;

        own.CopyFrom(style);
        return style = own;
    }

    /// <summary>
    ///     Gives the node something the tree paints by itself, after its <c>draw</c> callbacks: see
    ///     <see cref="NodeContent" />. Cheaper than a callback, which is one or two objects per node and frame.
    /// </summary>
    internal UINode Show(object content, Color tint = default)
    {
        Tree.Frame.Contents[_index] = new NodeContent { Value = content, Tint = tint };
        return this;
    }

    /// <summary>
    ///     A name for the IMGUI control this node draws, which no other node of any tree has, nor a later node that is
    ///     given the same key.
    /// </summary>
    internal string ControlName(string prefix)
    {
        var tree = Tree;
        return $"{prefix}_{tree.Id}_{Key}_{tree.Nodes.Generation(Key)}";
    }

    private UITree Tree => _tree != null && _tree.BuildCount == _build
        ? _tree
        : throw new InvalidOperationException(
            "A node can only be changed while the frame it belongs to is being built.");

    /// <summary>The tree, once the build the node belongs to is over and until the next one.</summary>
    private UITree Built => _tree != null && _tree.BuildCount == _build + 1
        ? _tree
        : throw new InvalidOperationException(
            "A node can only be read between its frame being built and the next one.");

    /// <summary>
    ///     Runs when the mouse was pressed and released on this node. The topmost node under the mouse that has a
    ///     click handler gets the click, so a button inside a clickable row takes its own clicks.
    /// </summary>
    /// <param name="bubble">
    ///     The click also goes on to the next clickable node under the mouse, after this one has handled it.
    /// </param>
    /// <exception cref="InvalidOperationException">
    ///     The node already has a click handler. It has room for one, and replacing it silently would take away what a
    ///     component does on a click (a button's sound, or that a disabled one does nothing).
    /// </exception>
    public UINode OnClick(Action<ClickEvent> handler, bool bubble = false)
    {
        ref var handlers = ref Want(Interact.Click | (bubble ? Interact.Bubble : Interact.None));
        if (handlers.Click != null)
            throw new InvalidOperationException(
                "The node already has a click handler. A component with an onClick argument sets it itself: pass the handler there.");
        handlers.Click = handler;
        return this;
    }

    /// <summary>
    ///     Runs on every repaint while the mouse is over this node and nothing drawn after it hides the mouse. A node can
    ///     have several, which run in the order they were set, so a caller can add to what a component does.
    /// </summary>
    public UINode OnHover(Action<Rect> handler)
    {
        ref var handlers = ref Want(Interact.Hover);
        handlers.Hover += handler;
        return this;
    }

    /// <summary>
    ///     Shows a tooltip while the mouse is over this node; null shows none. It takes a function, not the text, so that
    ///     the text is only made while it is shown and not on every build. A node can have several, which are all shown.
    /// </summary>
    public UINode Tooltip(Func<string?> text)
    {
        ref var handlers = ref Want(Interact.Hover);
        handlers.Tip += text;
        return this;
    }

    /// <summary>
    ///     Paints behind this node's own content: <paramref name="paint" /> runs with the node's rect before the node's
    ///     <c>draw</c> callback and its children. Of several, the one set last is painted first, so it ends up at the
    ///     bottom.
    /// </summary>
    public UINode Paint(Action<Rect> paint)
    {
        ref var draw = ref Tree.Frame.Draws[_index];
        draw = paint + draw;
        return this;
    }

    /// <summary>
    ///     Keeps the mouse from reaching everything drawn before this node (hover, clicks, scrolling) while it is over
    ///     the node's rect, e.g. for an overlay.
    /// </summary>
    public UINode Occlude()
    {
        Want(Interact.Occlude);
        return this;
    }

    /// <summary>
    ///     Draws this node and what is in it on top of the rest of the tree, out of the scroll views and clips it is in,
    ///     and keeps the mouse from what is under it (see <see cref="Occlude" />): for a popover or a dropdown.
    ///     <para>
    ///         Only drawing and the mouse change, not layout: give it <c>Absolute</c> and an inset to place it against
    ///         its parent without taking room there. Inside a scroll view it still counts towards how far that scrolls.
    ///         It cannot leave the window, and it is not drawn while the node it is in is scrolled out of sight.
    ///     </para>
    /// </summary>
    public UINode Overlay()
    {
        Want(Interact.Overlay | Interact.Occlude);
        return this;
    }

    private ref HandlerSet Want(Interact flags)
    {
        return ref Tree.Frame.Want(_index, flags);
    }
}