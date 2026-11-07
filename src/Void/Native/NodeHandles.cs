namespace Void.Native;

/// <summary>
///     Remembers, per node key, the style and content each node had last frame, and the style handle and measure
///     hash that came of them. Most nodes look the same every frame, and recognising that is much cheaper than
///     looking the style up in <see cref="StyleRegistry" /> or hashing the text again.
/// </summary>
internal sealed class NodeHandles
{
    private Entry[] _entries = new Entry[64];

    public uint Style(ulong key, Style? style)
    {
        ref var entry = ref EntryFor(key);
        if (style == null) return 0;

        // The same instance, unchanged since, or an equal one (e.g. built inline every frame).
        if (ReferenceEquals(style, entry.style) ? style.version == entry.styleVersion : style.Equals(entry.style))
            return entry.styleHandle;

        entry.style = style;
        entry.styleVersion = style.version;
        return entry.styleHandle = StyleRegistry.Get(style);
    }

    /// <returns>The hash the native side caches the content's measurements by, or 0 when there is nothing to measure.</returns>
    public ulong Measure(ulong key, LeafContext? context)
    {
        ref var entry = ref EntryFor(key);
        if (context == null) return 0;

        // Components usually create a new context every frame with the same values (often the same string).
        if (context.Equals(entry.context)) return entry.measureHash;

        entry.context = context;
        return entry.measureHash = context.MeasureHash();
    }

    /// <summary>Forgets a removed node, so its key starts fresh when it is reused.</summary>
    public void Forget(ulong key)
    {
        if (key < (ulong)_entries.Length) _entries[key] = default;
    }

    private ref Entry EntryFor(ulong key)
    {
        if (key >= (ulong)_entries.Length) Array.Resize(ref _entries, Math.Max(_entries.Length * 2, (int)key + 1));
        return ref _entries[key];
    }

    private struct Entry
    {
        public Style? style;
        public int styleVersion;
        public uint styleHandle;
        public LeafContext? context;
        public ulong measureHash;
    }
}
