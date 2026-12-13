using UnityEngine;
using Verse;

namespace Void;

/// <summary>
///     One popover of a tree, as its trigger and its content see it: whether it is open, and how to open or close it.
///     It is kept on the popover's node, so it is the same one for as long as that node is there.
/// </summary>
public sealed class PopoverHandle
{
    /// <summary>What Enter does while the popover is open; its content sets it, if anything.</summary>
    internal Action? Accept;

    internal PopoverAlign Align;

    /// <summary>Whether it was opened with the keyboard, for content that then starts on something.</summary>
    internal bool ByKeyboard;

    /// <summary>The trigger on screen, as of <see cref="SeenFrame" />.</summary>
    internal Rect Anchor;

    internal Action<UIBranch, PopoverHandle> Content = null!;
    internal RenderContext Context = RenderContext.Empty;

    /// <summary>
    ///     Gets the keys pressed while the popover is open and none is open from inside it; true for one it used. Its
    ///     content sets it, if it wants them.
    /// </summary>
    internal Func<KeyCode, bool>? KeyPressed;

    /// <summary>The window the trigger was last drawn in.</summary>
    internal Window? Owner;

    /// <summary>
    ///     The frame the trigger was last drawn in. A popover whose trigger is no longer drawn (scrolled out of sight,
    ///     on another tab, its window closed) closes.
    /// </summary>
    internal int SeenFrame = -1;

    internal PopoverSide Side;
    internal float? Width;
    internal PopoverWindow? Window;

    public bool IsOpen => Window is { Closing: false } window && Find.WindowStack.IsOpen(window);

    /// <summary>Opens the popover next to its trigger. Does nothing if it is open already.</summary>
    public void Open()
    {
        if (IsOpen) return;
        // One that is still waiting to close would be in the way of its replacement.
        Window?.Close(false);
        Window = new PopoverWindow(this, Owner);
        Find.WindowStack.Add(Window);
    }

    public void Close()
    {
        Close(false);
    }

    /// <param name="silent">For what makes a sound of its own as it closes the popover.</param>
    internal void Close(bool silent)
    {
        // Silent in any case if it is not open any more.
        Window?.Close(!silent);
        Window = null;
    }

    /// <summary>
    ///     Closes this popover and every popover it was opened from, as after choosing something in a submenu. The ones
    ///     inside close by themselves, once their triggers are no longer drawn.
    /// </summary>
    public void CloseAll()
    {
        var window = Window;
        while (window?.Owner is PopoverWindow outer) window = outer;
        window?.Close();
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    /// <summary>Notes where the trigger is, from its draw callback.</summary>
    internal void Track(Rect rect)
    {
        // Only a repaint: inside a clip that does not hold the mouse, other events do not have usable coordinates.
        if (Event.current.type != EventType.Repaint) return;

        Anchor = UI.GUIToScreenRect(rect);
        Owner = Find.WindowStack.currentlyDrawnWindow;
        SeenFrame = Time.frameCount;
    }
}
