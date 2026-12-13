using UnityEngine;

namespace Void.Components;

/// <summary>
///     Which entry of an open menu is highlighted, shared by the mouse and the arrow keys: it is what Enter picks.
/// </summary>
internal abstract class HighlightState
{
    private bool _byMouse;
    private Vector2 _mouse;

    /// <summary>The index of the highlighted entry; -1 for none.</summary>
    public int Highlight = -1;

    /// <summary>
    ///     The mouse is over an entry. It takes the highlight only once it moves, so that a mouse at rest does not take
    ///     it back from the arrow keys.
    /// </summary>
    public void Hover(int at, Vector2 mouse)
    {
        if (mouse == _mouse) return;
        _mouse = mouse;
        (Highlight, _byMouse) = (at, true);
    }

    /// <summary>The mouse is not over an entry, which keeps its highlight only if the mouse did not give it.</summary>
    public void Leave(int at)
    {
        if (_byMouse && Highlight == at) Highlight = -1;
    }

    /// <summary>
    ///     Moves the highlight to the next of <paramref name="count" /> entries that can be picked, going round at the
    ///     ends. False if none can.
    /// </summary>
    protected bool Step(int by, int count, Func<int, bool> enabled)
    {
        var at = Highlight < 0 && by < 0 ? 0 : Highlight;
        for (var tried = 0; tried < count; tried++)
        {
            at = (at + by + count) % count;
            if (!enabled(at)) continue;

            (Highlight, _byMouse) = (at, false);
            return true;
        }

        return false;
    }
}
