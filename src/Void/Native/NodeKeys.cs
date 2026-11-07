namespace Void.Native;

/// <summary>
///     A node as seen from C#: its key, which stays the same across frames as long as the node keeps its place.
/// </summary>
public readonly record struct UINode(ulong Key);

/// <summary>
///     Where a node sits in the tree: its parent, its sibling key (call site or explicit id) and, when siblings share
///     that key, which of them it is in call order.
/// </summary>
internal readonly record struct NodePath(ulong Parent, string Sibling, int Occurrence);

/// <summary>
///     Hands out node keys: small numbers that stay the same for as long as a node keeps its <see cref="NodePath" />.
///     Keys of removed nodes are reused, so they stay dense and the native side can keep its nodes in a plain array
///     indexed by key.
///     <para>
///         A node is removed when a build does not ask for its key: <see cref="Sweep" /> frees those keys after each
///         build. The native side notices the same thing by itself, so nothing is reported back.
///     </para>
/// </summary>
internal sealed class NodeKeys
{
    public const ulong Root = 0;

    /// <summary>Marks the slot of a key that is not in use.</summary>
    private const int Free = -1;

    private readonly Stack<ulong> _free = [];
    private readonly Dictionary<NodePath, ulong> _keys = [];

    /// <summary>The build (see <see cref="BeginFrame" />) that last asked for each key, indexed by key.</summary>
    private readonly List<int> _lastSeen = [0];

    /// <summary>How often each parent/sibling key pair was used this frame, to tell repeated siblings apart.</summary>
    private readonly Dictionary<(ulong parent, string sibling), int> _occurrences = [];

    /// <summary>The path of each key in use, indexed by key. The root has no path.</summary>
    private readonly List<NodePath> _paths = [default];

    private readonly List<(ulong key, NodePath path)> _released = [];

    private int _build;

    /// <summary>How many different keys, other than the root, this build has asked for.</summary>
    private int _seen;

    public void BeginFrame()
    {
        _occurrences.Clear();
        _build++;
        _seen = 0;
        _lastSeen[(int)Root] = _build;
    }

    public ulong Child(ulong parent, string sibling)
    {
        _occurrences.TryGetValue((parent, sibling), out var occurrence);
        _occurrences[(parent, sibling)] = occurrence + 1;

        var path = new NodePath(parent, sibling, occurrence);
        if (_keys.TryGetValue(path, out var key))
        {
            Touch(key);
            return key;
        }

        if (_free.Count > 0)
        {
            key = _free.Pop();
            _paths[(int)key] = path;
        }
        else
        {
            key = (ulong)_paths.Count;
            _paths.Add(path);
            _lastSeen.Add(Free);
        }

        _keys[path] = key;
        Touch(key);
        return key;
    }

    /// <summary>
    ///     Frees the keys the latest build did not ask for, because their nodes are gone, so they can be handed out
    ///     again. Call it after a build that completed: a build that stopped halfway has not asked for all of them.
    /// </summary>
    /// <returns>
    ///     The freed keys and where their nodes were, for cleaning up what was kept per node. The list is reused by
    ///     the next call.
    /// </returns>
    public List<(ulong key, NodePath path)> Sweep()
    {
        _released.Clear();

        // Every node in use was asked for, which is the case in most frames.
        if (_seen == _keys.Count) return _released;

        for (var key = 1; key < _lastSeen.Count; key++)
        {
            if (_lastSeen[key] == Free || _lastSeen[key] == _build) continue;

            var path = _paths[key];
            _keys.Remove(path);
            _free.Push((ulong)key);
            _lastSeen[key] = Free;
            _released.Add(((ulong)key, path));
        }

        return _released;
    }

    private void Touch(ulong key)
    {
        if (_lastSeen[(int)key] == _build) return;
        _lastSeen[(int)key] = _build;
        _seen++;
    }
}
