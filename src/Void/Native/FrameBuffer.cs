using UnityEngine;

namespace Void.Native;

/// <summary>What a node wants to know about the mouse. See <see cref="UITree" />.</summary>
[Flags]
internal enum Interact : byte
{
    None = 0,

    /// <summary>Has a click handler.</summary>
    Click = 1,

    /// <summary>Has a hover or tooltip handler.</summary>
    Hover = 2,

    /// <summary>Keeps the mouse from reaching everything drawn before it while it is over the node.</summary>
    Occlude = 4,

    /// <summary>A click on it does not stop at it: the next clickable node under the mouse gets the click too.</summary>
    Bubble = 8,

    /// <summary>The node and what is in it are drawn on top of the rest of the tree.</summary>
    Overlay = 16
}

/// <summary>The input of one node: what it wants, and where its handlers are.</summary>
internal struct NodeInput
{
    public Interact Flags;

    /// <summary>One more than the index into <see cref="FrameBuffer.HandlerSets" />, 0 for none.</summary>
    public int Handler;
}

/// <summary>
///     What a node shows that the tree can paint by itself, without a <c>draw</c> callback: a string, drawn with the
///     node's <see cref="TextStyle" />, or a <see cref="UnityEngine.Texture" />, drawn in <see cref="Tint" />.
/// </summary>
internal struct NodeContent
{
    public object? Value;
    public Color Tint;
}

/// <summary>The callbacks of a node. Only nodes that have any use a slot, so most nodes cost nothing.</summary>
internal struct HandlerSet
{
    public Action<ClickEvent>? Click;
    public Action<Rect>? Hover;
    public Func<string?>? Tip;
}

/// <summary>
///     One frame's description of the tree. Index <c>i</c> is the same node in all of the arrays: its
///     <see cref="NodeRecord" /> (in pre-order, so a parent comes before its children), its draw callback, its
///     content to measure (which <see cref="Measurer" /> finds by this index), the layout the native side writes
///     back for it, and what it wants from the mouse.
/// </summary>
internal sealed class FrameBuffer
{
    private const int InitialCapacity = 64;

    public LeafContext?[] Contexts = new LeafContext?[InitialCapacity];

    public NodeContent[] Contents = new NodeContent[InitialCapacity];

    public int Count;
    public Action<Rect>?[] Draws = new Action<Rect>?[InitialCapacity];

    public HandlerSet[] HandlerSets = new HandlerSet[8];
    public int HandlerCount;

    /// <summary>What each node wants from the mouse; most want nothing.</summary>
    public NodeInput[] Inputs = new NodeInput[InitialCapacity];

    public NodeOut[] Layouts = new NodeOut[InitialCapacity];

    /// <summary>The highest index of a node that wants something from the mouse, or -1: nothing after it needs a look.</summary>
    public int LastInteractive = -1;

    public NodeRecord[] Records = new NodeRecord[InitialCapacity];

    /// <summary>The style of each node, which can still change until the build is over.</summary>
    public Style?[] Styles = new Style?[InitialCapacity];

    /// <summary>How each node's text looks, worked out from the styles once the build is over.</summary>
    public TextStyle[] Text = new TextStyle[InitialCapacity];

    public void Clear()
    {
        // Release the previous frame's callbacks and contents so whatever they captured can be collected.
        Array.Clear(Draws, 0, Count);
        Array.Clear(Contexts, 0, Count);
        Array.Clear(Contents, 0, Count);
        Array.Clear(Styles, 0, Count);
        Array.Clear(Inputs, 0, Count);
        Array.Clear(HandlerSets, 0, HandlerCount);
        HandlerCount = 0;
        LastInteractive = -1;
        Count = 0;
    }

    /// <summary>
    ///     Appends a node and returns its index. Its children are the nodes appended until the matching
    ///     <see cref="Close" />.
    /// </summary>
    public int Open(ulong key, Action<Rect>? draw, Style? style, LeafContext? context)
    {
        if (Count == Records.Length)
        {
            Array.Resize(ref Records, Count * 2);
            Array.Resize(ref Contexts, Count * 2);
            Array.Resize(ref Contents, Count * 2);
            Array.Resize(ref Draws, Count * 2);
            Array.Resize(ref Layouts, Count * 2);
            Array.Resize(ref Inputs, Count * 2);
            Array.Resize(ref Styles, Count * 2);
            Array.Resize(ref Text, Count * 2);
        }

        // The style handle and measure hash are filled in once the build is over: see UITree.Resolve.
        Records[Count] = new NodeRecord { key = key };
        Styles[Count] = style;
        Contexts[Count] = context;
        Draws[Count] = draw;
        return Count++;
    }

    public void Close(int index)
    {
        Records[index].subtree_end = (uint)Count;
    }

    /// <summary>Adds <paramref name="flags" /> to what the node wants, and returns its handlers to fill in.</summary>
    public ref HandlerSet Want(int index, Interact flags)
    {
        ref var input = ref Inputs[index];
        input.Flags |= flags;
        if (index > LastInteractive) LastInteractive = index;

        if (input.Handler == 0)
        {
            if (HandlerCount == HandlerSets.Length) Array.Resize(ref HandlerSets, HandlerCount * 2);
            input.Handler = ++HandlerCount;
        }

        return ref HandlerSets[input.Handler - 1];
    }
}
