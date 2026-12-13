using System.Runtime.CompilerServices;
using UnityEngine;
using Void.Native;

namespace Void;

/// <summary>
///     Builder for creating a branch in a tree.
///     <para>
///         A <c>ref struct</c>: it only lives as long as the builder it was handed to. It cannot be stored, and a lambda
///         or local function cannot capture it, so a node cannot be added through the branch of an outer builder, which
///         would give it that branch's identity while it sits somewhere else in the tree.
///     </para>
/// </summary>
public readonly ref struct UIBranch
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

    internal RenderContext Context { get; }

    /// <summary>The node this branch adds to.</summary>
    internal ulong Key => _key;

    /// <summary>
    ///     State stored on the branch node, saved across frames, found by its type and <paramref name="key" />.
    ///     Should only store light component data, e.g. scroll position & input buffers.
    /// </summary>
    public T UpsertState<T>(string key, Func<T> init) where T : class
    {
        return _tree.Nodes.Upsert(_key, key, init, true);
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
    public void Provide<T>(T value, Action<UIBranch> builder, string? name = null)
    {
        builder(new UIBranch(_tree, _key, Context.With(value, name)));
    }

    /// <summary>
    ///     Read the context for a subtree.
    /// </summary>
    public T Inject<T>(string? name = null)
    {
        return Context.Get<T>(name);
    }

    /// <summary>
    ///     Read the context for a subtree when a component can render without it.
    /// </summary>
    public bool TryInject<T>(out T value, string? name = null)
    {
        return Context.TryGet(out value, name);
    }

    /// <param name="blocksInput">
    ///     Keeps the mouse from reaching everything drawn before this node (hover, clicks, scrolling) while it is over the
    ///     node's rect, e.g. for an overlay. Only the node's own subtree still sees the mouse. It also works inside a
    ///     scroll container: the node's rect is taken as it is on screen, scrolled and cut off by the views it is in.
    ///     A scroll container the node is inside of does not scroll while the mouse is over the node.
    /// </param>
    public UINode Div(Action<UIBranch>? builder = null, Action<Rect>? draw = null, LeafContext? context = null,
        Style? style = null, string? id = null, bool blocksInput = false,
        [CallerFilePath] string? file = null, [CallerLineNumber] int line = 0)
    {
        var key = _tree.Nodes.Child(_key, ResolveKey(id, file, line));
        var index = _tree.Frame.Open(key, draw, style, context);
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
        var made = CallerKeys[(file, line)] = $"{file}_{line}";
        SiteKey.Of(made).FromCallSite = true;
        return made;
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