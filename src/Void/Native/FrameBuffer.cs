using UnityEngine;

namespace Void.Native;

/// <summary>
///     One frame's description of the tree. Index <c>i</c> is the same node in all four arrays: its
///     <see cref="NodeRecord" /> (in pre-order, so a parent comes before its children), its draw callback, its
///     content to measure (which <see cref="Measurer" /> finds by this index), and the layout the native side writes
///     back for it.
/// </summary>
internal sealed class FrameBuffer
{
    private const int InitialCapacity = 64;

    /// <summary>Indices of the nodes that keep the mouse from reaching what is drawn before them, see <see cref="UITree" />.</summary>
    public readonly List<int> Blockers = [];

    public LeafContext?[] Contexts = new LeafContext?[InitialCapacity];

    public int Count;
    public Action<Rect>?[] Draws = new Action<Rect>?[InitialCapacity];

    /// <summary>The callbacks that run after a node's whole subtree is drawn, see <see cref="UIBranch.Div" />.</summary>
    public Action<Rect>?[] DrawsAfter = new Action<Rect>?[InitialCapacity];
    public NodeOut[] Layouts = new NodeOut[InitialCapacity];
    public NodeRecord[] Records = new NodeRecord[InitialCapacity];

    public void Clear()
    {
        // Release the previous frame's callbacks and contents so whatever they captured can be collected.
        Array.Clear(Draws, 0, Count);
        Array.Clear(DrawsAfter, 0, Count);
        Array.Clear(Contexts, 0, Count);
        Blockers.Clear();
        Count = 0;
    }

    /// <summary>
    ///     Appends a node and returns its index. Its children are the nodes appended until the matching
    ///     <see cref="Close" />.
    /// </summary>
    public int Open(ulong key, Action<Rect>? draw, uint style, LeafContext? context, ulong measureHash,
        Action<Rect>? drawAfter = null)
    {
        if (Count == Records.Length)
        {
            Array.Resize(ref Records, Count * 2);
            Array.Resize(ref Contexts, Count * 2);
            Array.Resize(ref Draws, Count * 2);
            Array.Resize(ref DrawsAfter, Count * 2);
            Array.Resize(ref Layouts, Count * 2);
        }

        Records[Count] = new NodeRecord { key = key, style = style, measure_hash = measureHash };
        Contexts[Count] = measureHash != 0 ? context : null;
        Draws[Count] = draw;
        DrawsAfter[Count] = drawAfter;
        return Count++;
    }

    public void Close(int index)
    {
        Records[index].subtree_end = (uint)Count;
    }
}