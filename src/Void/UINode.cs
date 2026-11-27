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
public readonly struct UINode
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

    /// <summary>Runs on every repaint while the mouse is over this node and nothing drawn after it hides the mouse.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The node already has a hover handler. It has room for one, and replacing it silently would lose the other; do
    ///     both in one handler.
    /// </exception>
    public UINode OnHover(Action<Rect> handler)
    {
        ref var handlers = ref Want(Interact.Hover);
        if (handlers.Hover != null)
            throw new InvalidOperationException("The node already has a hover handler: do both in one.");
        handlers.Hover = handler;
        return this;
    }

    /// <summary>
    ///     Shows a tooltip while the mouse is over this node; null shows none. It takes a function, not the text, so that
    ///     the text is only made while it is shown and not on every build.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The node already has a tooltip. It has room for one, and replacing it silently would lose the other.
    /// </exception>
    public UINode Tooltip(Func<string?> text)
    {
        ref var handlers = ref Want(Interact.Hover);
        if (handlers.Tip != null)
            throw new InvalidOperationException("The node already has a tooltip.");
        handlers.Tip = text;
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

    private ref HandlerSet Want(Interact flags)
    {
        if (_tree == null || _tree.BuildCount != _build)
            throw new InvalidOperationException("A node's handlers can only be set while the frame it belongs to is being built.");
        return ref _tree.Frame.Want(_index, flags);
    }
}
