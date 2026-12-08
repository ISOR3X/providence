using UnityEngine;
using Verse;
using Void.Components;
using static Void.Dev.Tests.TestAssert;
using static Void.Styles;

namespace Void.Dev.Tests;

/// <summary>What is kept between builds, what is provided down a tree, and failing builds.</summary>
internal static class StateTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("state", "nodes from one call site have their own state",
            StatePerNode);
        yield return new TestCase("state", "inputs from one call site are named apart and drawing them writes nothing",
            FocusPerNode, true);
        yield return new TestCase("state", "collapsibles from one call site open on their own",
            CollapsiblesApart, true);
        yield return new TestCase("state", "state and context are found by type",
            TypedStateAndContext);
        yield return new TestCase("state", "a build that throws is replaced by a notice and tried again",
            BuildThrows);
    }

    private static void StatePerNode()
    {
        using var tree = new UITree();
        var states = new List<List<int>>();
        tree.Build(root =>
        {
            for (var i = 0; i < 2; i++) states.Add(root.Div().UpsertState("list", () => new List<int>()));
        });

        Expect(!ReferenceEquals(states[0], states[1]), "two nodes from one call site share their state");
    }

    // Two inputs from one call site, each in a parent of its own, holding more than their maximum. They once shared a
    // control name, so both took themselves to be focused. Each must have a name of its own, and merely drawing a value
    // that is out of range must not write to it, focused or not. (The mouse is not involved: Mouse.IsOver is always
    // false outside a window, where tests draw.)
    private static void FocusPerNode()
    {
        using var tree = new UITree();
        var committed = new List<int>();
        var names = new string[2];

        // A first pass, so the controls exist to be focused. A key event, so that the next build is not skipped.
        Send();
        Expect(!string.IsNullOrEmpty(names[0]) && names[0] != names[1],
            $"the inputs are named '{names[0]}' and '{names[1]}', not each their own");
        GUI.FocusControl(names[0]);

        Send();
        Expect(committed.Count == 0,
            $"drawing untouched inputs committed [{string.Join(",", committed)}], expected nothing");
        GUIUtility.keyboardControl = 0;

        void Send()
        {
            var e = Event.current;
            var saved = e.type;
            try
            {
                e.type = EventType.KeyUp;
                tree.Build(root =>
                {
                    for (var i = 0; i < 2; i++)
                    {
                        var index = i;
                        root.Div(row => names[index] = row.InputNumber(20, _ => committed.Add(index), 0, 10)
                            .ControlName("VoidInputNumber"), style: Box().H(30f).FlexNone());
                    }
                }, Column().Size(400f, 300f));
                tree.Draw(new Rect(0f, 0f, 400f, 300f));
            }
            finally
            {
                e.type = saved;
            }
        }
    }

    private static void CollapsiblesApart()
    {
        using var tree = new UITree();
        var built = new List<int>();

        // A click on the first header (the top of the tree), then one build more to see what is open.
        foreach (var type in new[] { EventType.MouseDown, EventType.MouseUp, EventType.Repaint })
        {
            var e = Event.current;
            var (saved, real) = (e.type, e.mousePosition);
            try
            {
                e.type = type;
                built.Clear();
                tree.Build(root =>
                {
                    for (var i = 0; i < 2; i++)
                    {
                        var index = i;
                        root.Collapsible($"Section {index}", c =>
                        {
                            built.Add(index);
                            c.Div(style: Box().H(20f));
                        });
                    }
                }, Column().Size(400f, 300f));
                tree.Draw(new Rect(real.x - 50f, real.y - 5f, 400f, 300f));
            }
            finally
            {
                e.type = saved;
                GUIUtility.hotControl = 0;
            }
        }

        Expect(built.SequenceEqual([0]),
            $"after opening the first, [{string.Join(",", built)}] were open, expected [0]");
    }

    private static void TypedStateAndContext()
    {
        using var tree = new UITree();
        var list = false;
        var found = "";

        tree.Build(root =>
        {
            var node = root.Div();
            node.UpsertState("x", () => new List<int>());
            // The same name for another type is other state, not a failed cast.
            list = node.UpsertState("x", () => new List<string>()).Count == 0;

            root.Provide("outer", b => b.Provide(7, inner => inner.Provide("named", deepest =>
                found = $"{deepest.Inject<string>()},{deepest.Inject<int>()},{deepest.Inject<string>("n")}," +
                        $"{deepest.TryInject<float>(out _)}", "n")));
        });

        Expect(list, "state of two types under one name collided");
        Expect(found == "outer,7,named,False", $"context gave [{found}]");
    }

    private static void BuildThrows()
    {
        using var tree = new UITree();
        tree.Build(_ => throw new InvalidOperationException("on purpose"));

        var logged = Errors.Count(error => error.Contains("on purpose"));
        Errors.RemoveAll(error => error.Contains("on purpose"));
        Expect(logged == 1, $"the failure was logged {logged} times");
        Expect(tree.NodeCount == 0, $"a failed build left {tree.NodeCount} nodes");

        // The same frame: nothing was built, so this is not skipped.
        tree.Build(root => root.Div());
        Expect(tree.NodeCount == 2, $"the next build gave {tree.NodeCount} nodes");
    }
}