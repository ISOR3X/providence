using UnityEngine;
using static Void.Styles;

namespace Void.Dev.Tests;

/// <summary>Sends a tree events from inside a real paint pass.</summary>
internal static class TestTree
{
    /// <summary>
    ///     A press, a release and a repaint with the real mouse at <paramref name="at" /> in a tree of 400 by 300.
    ///     Returns where the tree was drawn.
    /// </summary>
    public static Vector2 Probe(UITree tree, Action<UIBranch> build, Vector2 at)
    {
        var e = Event.current;
        var (saved, real) = (e.type, e.mousePosition);
        var origin = real - at;
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp, EventType.Repaint })
        {
            try
            {
                e.type = type;
                tree.Build(root => build(root), Column().Size(400f, 300f).ItemsStart());
                tree.Draw(new Rect(origin.x, origin.y, 400f, 300f));
            }
            finally
            {
                e.type = saved;
                GUIUtility.hotControl = 0;
            }
        }

        return origin;
    }
}
