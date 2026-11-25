using System.Runtime.CompilerServices;
using UnityEngine;
using Void.Native;

namespace Void;

/// <summary>
///     Builder for creating a branch in a tree.
/// </summary>
public class UIBranch
{
    private static readonly Dictionary<(string file, int line), string> CallerKeys = new(new CallerComparer());
    private readonly ulong _key;
    private readonly UITree _tree;

    internal UIBranch(UITree tree, ulong key, RenderContext? context = null)
    {
        _tree = tree;
        _key = key;
        Context = context ?? RenderContext.Empty;
    }

    private RenderContext Context { get; }

    /// <summary>
    ///     State stored on the branch node, saved across frames.
    ///     Should only store light component data, e.g. scroll position & input buffers.
    /// </summary>
    public T UpsertState<T>(string key, Func<T> init) where T : class
    {
        return _tree.Nodes.Upsert(_key, key, init);
    }

    /// <summary>
    ///     Get state for the branch node by key. Instead of calling an initializer when state isnt found, this returns null.
    /// </summary>
    public T? GetState<T>(string key) where T : class
    {
        return _tree.Nodes.Get<T>(_key, key);
    }

    /// <summary>
    ///     Extend the context for a subtree.
    ///     Note that while it creates a new UIBranch instance it does not create any new nodes on the native tree.
    /// </summary>
    public void Provide<T>(string key, T value, Action<UIBranch> builder)
    {
        builder(new UIBranch(_tree, _key, Context.With(key, value)));
    }

    /// <summary>
    ///     Read the context for a subtree.
    /// </summary>
    public T Inject<T>(string key)
    {
        return Context.Get<T>(key);
    }

    /// <summary>
    ///     Read the context for a subtree when a component can render without it.
    /// </summary>
    public bool TryInject<T>(string key, out T value)
    {
        return Context.TryGet(key, out value);
    }

    /// <param name="blocksInput">
    ///     Keeps the mouse from reaching everything drawn before this node (hover, clicks, scrolling) while it is over the
    ///     node's rect, e.g. for an overlay. Only the node's own subtree still sees the mouse. It also works inside a
    ///     scroll container: the node's rect is taken as it is on screen, scrolled and cut off by the views it is in.
    ///     A scroll container the node is inside of does not scroll while the mouse is over the node.
    /// </param>
    /// <param name="drawAfter">
    ///     Being replaced by <see cref="UINode.OnClick" /> and <see cref="UINode.OnHover" /> on the returned node, which
    ///     go by where the nodes are on screen and so do not have to wait for the children to be drawn.
    ///     Called once this node's whole subtree is drawn. A node's own <paramref name="draw" /> comes before its
    ///     children's, so it cannot tell whether one of them took an input event; this can. IMGUI controls mark the
    ///     events they act on as used (<c>Event.current.type == EventType.Used</c>), so a node that reacts to input
    ///     (a clickable row) should do it here, and only for events still unused. The mouse is hidden from it by
    ///     <paramref name="blocksInput" /> nodes exactly as it is from <paramref name="draw" />.
    /// </param>
    public UINode Div(Action<UIBranch>? builder = null, Action<Rect>? draw = null, LeafContext? context = null,
        Style? style = null, string? id = null, bool blocksInput = false, Action<Rect>? drawAfter = null,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var key = _tree.Nodes.Child(_key, ResolveKey(id, file, line));
        var index = _tree.Frame.Open(key, draw, _tree.Nodes.Style(key, style), context,
            _tree.Nodes.Measure(key, context), drawAfter);
        if (blocksInput) _tree.Frame.Want(index, Interact.Occlude);

        // Children append themselves after this node; Close records where its subtree ends.
        // Context rides along to children; the tree itself never stores it.
        // Closed even when the builder throws, so whoever catches that (Providence's section guard) is left with a
        // balanced tree and can draw an error notice in place of what failed.
        try
        {
            builder?.Invoke(new UIBranch(_tree, key, Context));
        }
        finally
        {
            _tree.Frame.Close(index);
        }

        return new UINode(key, _tree, index);
    }

    /// <summary>
    ///     Explicit id if given, otherwise a key for the call site, built once and reused.
    /// </summary>
    public static string ResolveKey(string? id, string? file, int line)
    {
        if (id != null) return id;
        if (file == null) throw new ArgumentNullException(nameof(file), "No id and no caller file path.");
        if (CallerKeys.TryGetValue((file, line), out var key)) return key;
        return CallerKeys[(file, line)] = $"{file}_{line}";
    }

    /// <summary>
    ///     Call sites by the instance of their file path, not its text: the compiler passes the same interned literal
    ///     from every call in a file, and hashing a 90 character path on every node was a measurable cost. A different
    ///     instance of the same path just gets a key of its own, which is equal by text (see <c>SiteKey</c>).
    /// </summary>
    private sealed class CallerComparer : IEqualityComparer<(string file, int line)>
    {
        public bool Equals((string file, int line) x, (string file, int line) y)
        {
            return ReferenceEquals(x.file, y.file) && x.line == y.line;
        }

        public int GetHashCode((string file, int line) obj)
        {
            return HashCode.Combine(RuntimeHelpers.GetHashCode(obj.file), obj.line);
        }
    }
}