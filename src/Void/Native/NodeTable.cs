using Verse;

namespace Void.Native;

/// <summary>
///     Where a node sits in the tree: its parent, its sibling key (call site or explicit id) and, when siblings share
///     that key, which of them it is in call order.
/// </summary>
internal readonly record struct NodePath(ulong Parent, SiteKey Sibling, int Occurrence);

/// <summary>
///     A sibling key (a call site or an explicit id) with its hash computed once. Hashing the text of a call-site key
///     (a file path and a line) for every node of every frame was the single most expensive step of a build.
///     Equality is by text, so two keys made from different instances of the same string are still the same key; the
///     reference check just makes the usual case a pointer comparison.
/// </summary>
internal sealed class SiteKey : IEquatable<SiteKey>
{
    // Weak on the string instance: call sites and literal ids live for ever, an id built per frame goes with its string.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<string, SiteKey> Known = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<string, SiteKey>.CreateValueCallback Create =
        name => new SiteKey(name);

    public readonly int Hash;
    public readonly string Name;

    /// <summary>Whether it was made for a call site, as opposed to given as an id.</summary>
    public bool FromCallSite;

    private SiteKey(string name)
    {
        Name = name;
        Hash = name.GetHashCode();
    }

    public bool Equals(SiteKey? other)
    {
        return ReferenceEquals(this, other) || (other is not null && Hash == other.Hash && Name == other.Name);
    }

    public static SiteKey Of(string name)
    {
        return Known.GetValue(name, Create);
    }

    public override bool Equals(object? obj)
    {
        return obj is SiteKey other && Equals(other);
    }

    public override int GetHashCode()
    {
        return Hash;
    }
}

/// <summary>
///     Everything C# keeps per node, in one place and indexed by the node's key.
///     <list type="bullet">
///         <item>
///             Its key: small numbers that stay the same for as long as a node keeps its <see cref="NodePath" />.
///             Keys of removed nodes are reused, so they stay dense and the native side can keep its nodes in a plain
///             array indexed by key.
///         </item>
///         <item>
///             The style and content it had last frame, with the style handle and measure hash that came of them. Most
///             nodes look the same every frame, and recognising that is much cheaper than looking the style up in
///             <see cref="StyleRegistry" /> or hashing the text again.
///         </item>
///         <item>Component state, kept until the node disappears.</item>
///     </list>
///     A node is removed when a build does not ask for its key: <see cref="Sweep" /> frees those keys after each build,
///     and everything kept for them with it. The native side notices the same thing by itself, so nothing is reported
///     back.
/// </summary>
internal sealed class NodeTable
{
    public const ulong Root = 0;

    /// <summary>Marks the slot of a key that is not in use.</summary>
    private const int Free = -1;

    private readonly Stack<ulong> _free = [];
    private readonly Dictionary<NodePath, ulong> _keys = [];

    /// <summary>How often each parent/sibling key pair was used this frame, to tell repeated siblings apart.</summary>
    private readonly Dictionary<(ulong parent, SiteKey sibling), int> _occurrences = [];

    private int _build;

    /// <summary>How many different keys, other than the root, this build has asked for.</summary>
    private int _seen;

    /// <summary>Indexed by key. Slots past <see cref="_used" /> have never been handed out.</summary>
    private Slot[] _slots = new Slot[64];

    /// <summary>One more than the highest key ever handed out.</summary>
    private int _used = 1;

    public void BeginFrame()
    {
        _occurrences.Clear();
        _build++;
        _seen = 0;
        _slots[Root].lastSeen = _build;
    }

    public ulong Child(ulong parent, string siblingName)
    {
        var sibling = SiteKey.Of(siblingName);

        // One lookup both finds how often this sibling key was used and counts this use.
        ref var uses = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(
            _occurrences, (parent, sibling), out _);
        var occurrence = uses++;

        var path = new NodePath(parent, sibling, occurrence);
        if (_keys.TryGetValue(path, out var key))
        {
            Touch(key);
            return key;
        }

        if (_free.Count > 0)
        {
            key = _free.Pop();
        }
        else
        {
            key = (ulong)_used++;
            if (key >= (ulong)_slots.Length) Array.Resize(ref _slots, _slots.Length * 2);
        }

        _slots[key].path = path;
        _keys[path] = key;
        Touch(key);
        return key;
    }

    /// <summary>
    ///     Frees the keys the latest build did not ask for, because their nodes are gone, so they can be handed out
    ///     again, and drops everything kept for them. Call it after a build that completed: a build that stopped
    ///     halfway has not asked for all of them.
    /// </summary>
    public void Sweep()
    {
        // Every node in use was asked for, which is the case in most frames.
        if (_seen == _keys.Count) return;

        for (var key = 1; key < _used; key++)
        {
            ref var slot = ref _slots[key];
            if (slot.lastSeen == Free || slot.lastSeen == _build) continue;

            var path = slot.path;
            var generation = slot.generation;
            slot = default;
            slot.lastSeen = Free;
            slot.generation = generation + 1;
            _keys.Remove(path);
            _free.Push((ulong)key);
        }
    }

    /// <summary>
    ///     How many nodes had the key before the one that has it now. A key and its generation name one node for good,
    ///     which is what to compare for anything that outlives a build.
    /// </summary>
    public uint Generation(ulong key)
    {
        return _slots[key].generation;
    }

    /// <summary>Where the node with the key sits. Not for the root, which sits nowhere.</summary>
    public NodePath PathOf(ulong key)
    {
        return _slots[key].path;
    }

    /// <summary>The state kept on a node, as type and name.</summary>
    public IEnumerable<string> StateNames(ulong key)
    {
        return _slots[key].state?.Keys.Select(state => $"{state.type.Name} \"{state.name}\"") ?? [];
    }

    /// <returns>The handle of the style the native side knows, or 0 for the default style.</returns>
    public uint Style(ulong key, Style? style)
    {
        if (style == null) return 0;

        ref var slot = ref _slots[key];

        // The same instance, unchanged since.
        if (ReferenceEquals(style, slot.style) && style.version == slot.styleVersion) return slot.styleHandle;

        // Or one with the same layout, e.g. built inline every frame. Compared with the registry's own copy, which
        // nobody changes.
        if (slot.registered == null || !style.Equals(slot.registered))
            slot.styleHandle = StyleRegistry.Get(style, out slot.registered);

        slot.style = style;
        slot.styleVersion = style.version;
        return slot.styleHandle;
    }

    /// <summary>
    ///     The node's own style, for changes made on the node itself. The same instance for as long as the node exists,
    ///     so changing a node costs no allocation after the first time.
    /// </summary>
    public Style OwnStyle(ulong key)
    {
        return _slots[key].own ??= new Style();
    }

    /// <returns>The hash the native side caches the content's measurements by, or 0 when there is nothing to measure.</returns>
    public ulong Measure(ulong key, LeafContext? context, ulong environment)
    {
        if (context is not { } content) return 0;

        ref var slot = ref _slots[key];

        // Components usually pass the same values every frame (often the same string).
        if (slot.environment == environment && slot.context is { } last && last.Equals(content))
            return slot.measureHash;

        slot.context = content;
        slot.environment = environment;
        return slot.measureHash = content.MeasureHash(environment);
    }

    /// <summary>
    ///     The state of type <typeparamref name="T" /> stored on <paramref name="node" /> under <paramref name="key" />,
    ///     created with <paramref name="init" /> the first time. State must be a reference type so components can change
    ///     it.
    /// </summary>
    /// <param name="warnIfPositional">
    ///     With debug drawing on, say so when the node's state is told apart from a sibling's only by their order.
    /// </param>
    public T Upsert<T>(ulong node, string key, Func<T> init, bool warnIfPositional = false) where T : class
    {
        ref var slot = ref _slots[node];
        var states = slot.state ??= [];
        if (states.TryGetValue((typeof(T), key), out var existing)) return (T)existing;

        if (warnIfPositional && VoidMod.Settings.drawDebug) WarnIfPositional(slot.path, typeof(T));

        var created = init();
        states[(typeof(T), key)] = created;
        return created;
    }

    public T? Get<T>(ulong node, string key) where T : class
    {
        var states = _slots[node].state;
        return states != null && states.TryGetValue((typeof(T), key), out var existing) ? (T)existing : null;
    }

    // Reordering or removing an earlier sibling hands such a node's state to another one.
    private static void WarnIfPositional(NodePath path, Type state)
    {
        if (path.Occurrence == 0 || !path.Sibling.FromCallSite) return;

        Log.WarningOnce(
            $"[{VoidMod.ModName}] {state.Name} is kept on a node that only its position tells apart from its siblings " +
            $"({path.Sibling.Name}). Give it an id if they can be reordered or removed.",
            path.Sibling.Hash ^ state.GetHashCode());
    }

    private void Touch(ulong key)
    {
        ref var slot = ref _slots[key];
        if (slot.lastSeen == _build) return;
        slot.lastSeen = _build;
        _seen++;
    }

    private struct Slot
    {
        /// <summary>Where the node sits. Meaningless for a free key.</summary>
        public NodePath path;

        /// <summary>The build (see <see cref="BeginFrame" />) that last asked for the key, or <see cref="Free" />.</summary>
        public int lastSeen;

        /// <summary>Counts the nodes that had this key. See <see cref="NodeTable.Generation" />.</summary>
        public uint generation;

        public Style? style;
        public int styleVersion;
        public uint styleHandle;
        public Style? registered;
        public Style? own;

        public LeafContext? context;
        public ulong measureHash;
        public ulong environment;

        public Dictionary<(Type type, string name), object>? state;
    }
}