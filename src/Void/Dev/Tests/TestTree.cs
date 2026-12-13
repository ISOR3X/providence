using System.Collections;
using UnityEngine;
using Verse;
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

        return origin;
    }

    /// <summary>Runs an action as if the current event were of this type, and a press of this key if one is given.</summary>
    public static void As(EventType type, Action action, KeyCode key = KeyCode.None)
    {
        var e = Event.current;
        var (savedType, savedKey) = (e.type, e.keyCode);
        try
        {
            (e.type, e.keyCode) = (type, key);
            action();
        }
        finally
        {
            (e.type, e.keyCode) = (savedType, savedKey);
        }
    }

    /// <summary>A key pressed while a window looks on from outside its contents.</summary>
    public static void Press(Window window, KeyCode key)
    {
        As(EventType.KeyDown, window.ExtraOnGUI, key);
    }

    /// <summary>Enter, the whole way through the window stack.</summary>
    public static void PressAccept()
    {
        As(EventType.KeyDown, () => Find.WindowStack.Notify_PressedAccept(), KeyCode.Return);
    }

    /// <summary>Runs steps with a window on the window stack that has drawn a few frames.</summary>
    public static IEnumerator With<T>(T window, Func<T, IEnumerator> body) where T : Window
    {
        try
        {
            Find.WindowStack.Add(window);
            yield return 5;

            var steps = body(window);
            while (steps.MoveNext()) yield return steps.Current;
        }
        finally
        {
            Find.WindowStack.TryRemove(window, false);
        }
    }
}

/// <summary>A window without a look of its own that builds and draws a tree, for tests to put on the stack.</summary>
internal abstract class TreeWindow : Window
{
    private readonly Vector2 _size;

    protected readonly UITree Tree = new();

    protected TreeWindow(float width, float height)
    {
        _size = new Vector2(width, height);
        doWindowBackground = false;
        closeOnClickedOutside = false;
    }

    public override Vector2 InitialSize => _size;
    public override float Margin => 0f;

    protected abstract void Build(UIBranch b);

    public override void DoWindowContents(Rect inRect)
    {
        Tree.Build(root => Build(root), Column().SizeFull());
        Tree.Draw(inRect);
    }

    public override void PostClose()
    {
        base.PostClose();
        Tree.Dispose();
    }
}
