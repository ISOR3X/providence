using UnityEngine;

namespace Void;

/// <summary>
///     Who the mouse wheel belongs to. As on the web, a gesture (turns of the wheel with no pause and the mouse at rest)
///     goes to one scroll view: the first to take it, which is the innermost one under the mouse that can move that way.
///     It keeps the gesture at its end too, so only a new one carries on to the view around it, and a view that the
///     content moves under the mouse does not take over. Turning the wheel back starts a new gesture.
/// </summary>
public static class WheelLatch
{
    /// <summary>A pause this long ends a gesture.</summary>
    private const float HoldSeconds = 1f;

    /// <summary>The mouse moving further than this ends it too.</summary>
    internal const float MouseSlack = 8f;

    private static float _last = float.NegativeInfinity;
    private static object? _owner;
    private static Vector2 _delta;
    private static Vector2 _mouse;

    /// <summary>
    ///     Whether the wheel scrolled something a moment ago. Wheel-driven inputs then let it pass, so a scroll is not
    ///     taken by whatever it sweeps over.
    /// </summary>
    public static bool Active => Time.realtimeSinceStartup - _last < HoldSeconds;

    /// <summary>Whose gesture a turn of the wheel by <paramref name="delta" /> is part of; null if it starts a new one.</summary>
    /// <param name="mouse">Where the mouse is on the screen, the same for every view.</param>
    internal static object? Owner(Vector2 delta, Vector2 mouse)
    {
        var goesOn = Active && Vector2.Dot(delta, _delta) > 0f &&
                     (mouse - _mouse).sqrMagnitude <= MouseSlack * MouseSlack;
        return goesOn ? _owner : null;
    }

    /// <summary>Gives <paramref name="owner" /> the gesture, or carries it on.</summary>
    internal static void Claim(object owner, Vector2 delta, Vector2 mouse)
    {
        _last = Time.realtimeSinceStartup;
        _owner = owner;
        _delta = delta;
        _mouse = mouse;
    }

    /// <summary>Ends the gesture, as a pause would; for tests.</summary>
    internal static void Reset()
    {
        _last = float.NegativeInfinity;
        _owner = null;
    }
}
