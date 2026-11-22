namespace Providence;

public class HistoryStack
{
    /// <summary>
    ///     WeakReference as objects may be dropped throughout the HistoryStack lifetime.
    /// </summary>
    private readonly List<WeakReference<object>> _entries = [];

    private int _index = -1;

    public bool CanGoBack
    {
        get
        {
            Prune();
            return _index > 0;
        }
    }

    public bool CanGoForward
    {
        get
        {
            Prune();
            return _index < _entries.Count - 1;
        }
    }

    /// <summary>Forgets everything, for when the objects belong to a game that is over.</summary>
    public void Clear()
    {
        _entries.Clear();
        _index = -1;
    }

    public object? Back()
    {
        return Step(-1);
    }

    public object? Forward()
    {
        return Step(+1);
    }

    /// <summary>
    ///     Push a new object onto the history stack.
    /// </summary>
    public void Push(object target)
    {
        // Skip if the object of the current index matches the target
        if (TryGet(_index, out var cur) && ReferenceEquals(cur, target)) return;
        // Drop forward history
        _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        _entries.Add(new WeakReference<object>(target));
        _index++;
    }

    /// <summary>
    ///     Take a step in the history, over to the next entry once the dead ones are gone (see <see cref="Prune" />).
    /// </summary>
    private object? Step(int dir)
    {
        Prune();
        var i = _index + dir;
        if (!TryGet(i, out var o)) return null;
        _index = i;
        return o;
    }

    /// <summary>
    ///     Removes the entries whose object is gone: dropped, or still there but removed from the game (a weak reference
    ///     only goes once the collector has run). The current entry stays whatever it is, since that is where we are; the
    ///     editor moves off it by itself.
    /// </summary>
    private void Prune()
    {
        for (var i = _entries.Count - 1; i >= 0; i--)
        {
            if (i == _index || TryGet(i, out _)) continue;
            _entries.RemoveAt(i);
            if (i < _index) _index--;
        }
    }

    private bool TryGet(int i, out object? o)
    {
        o = null;
        return i >= 0 && i < _entries.Count && _entries[i].TryGetTarget(out o) && CrumbInfo.IsValid(o);
    }
}
