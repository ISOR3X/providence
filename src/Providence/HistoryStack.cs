namespace Providence;

public class HistoryStack
{
    /// <summary>
    /// WeakReference as objects may be dropped throughout the HistoryStack lifetime.
    /// </summary>
    readonly List<WeakReference<object>> _entries = [];
    int _index = -1;

    public bool CanGoBack => _index > 0;
    public bool CanGoForward => _index < _entries.Count - 1;

    public object? Back() => Step(-1);
    public object? Forward() => Step(+1);

    /// <summary>
    /// Push a new object onto the history stack.
    /// </summary>
    public void Push(object target)
    {
        // Skip if the object of the current index matches the target
        if (TryGet(_index, out var cur) && ReferenceEquals(cur, target)) return;
        // Drop forward history
        _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        _entries.Add(new(target));
        _index++;
    }

    /// <summary>
    /// Take a step in the history. Skips history items that reference a now-dropped object.
    /// </summary>
    object? Step(int dir)
    {
        for (var i = _index + dir; i >= 0 && i < _entries.Count; i += dir)
            if (TryGet(i, out var o)) { _index = i; return o; }
        return null;
    }

    bool TryGet(int i, out object? o)
    {
        o = null;
        return i >= 0 && i < _entries.Count && _entries[i].TryGetTarget(out o);
    }
}
