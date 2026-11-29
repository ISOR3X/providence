using UnityEngine;
using Void.Windows;
using static Void.Dev.Tests.TestAssert;

namespace Void.Dev.Tests;

/// <summary>The component showcase uses every component, so drawing it is a check on all of them.</summary>
internal static class ShowcaseTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new TestCase("showcase", "every tab of the component showcase draws, popovers included",
            EveryTabDraws, NeedsPaint: true);
    }

    // A window per tab, as a tree is only built once a frame. A build that throws logs an error.
    private static void EveryTabDraws()
    {
        var e = Event.current;
        var saved = e.type;
        try
        {
            e.type = EventType.Repaint;
            foreach (var tab in (Window_ComponentShowcase.Tab[])Enum.GetValues(typeof(Window_ComponentShowcase.Tab)))
            {
                var window = new Window_ComponentShowcase();
                window.ShowEverything(tab);
                var errors = Errors.Count;
                window.DoWindowContents(new Rect(0f, 0f, 724f, 724f));
                window.PostClose();
                Expect(Errors.Count == errors, $"the {tab} tab logged an error");
            }
        }
        finally
        {
            e.type = saved;
        }
    }
}
