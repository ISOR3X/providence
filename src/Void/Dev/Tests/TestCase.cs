using System.Collections;

namespace Void.Dev.Tests;

/// <summary>One test: the suite it belongs to, its name, and what it does.</summary>
public sealed record TestCase(string Suite, string Name, Action Run, bool NeedsPaint = false)
{
    /// <summary>
    ///     A test that takes more than one frame, such as one with windows on the stack. Its steps are run from repaints:
    ///     <c>yield return null</c> goes on at the next one, <c>yield return 3</c> three later.
    /// </summary>
    public TestCase(string suite, string name, Func<IEnumerator> steps) : this(suite, name, static () => { })
    {
        Steps = steps;
    }

    /// <summary>Run in place of <see cref="Run" />.</summary>
    public Func<IEnumerator>? Steps { get; }
}

/// <summary>
///     How a test says what is wrong. A test fails on anything it <see cref="Expect" />s that is not so, on an
///     exception, and on any error the game logs while it runs (see <see cref="Errors" />).
/// </summary>
public static class TestAssert
{
    /// <summary>What the running test has found wrong so far.</summary>
    public static readonly List<string> Problems = [];

    /// <summary>The errors the game logged since the running test started.</summary>
    public static readonly List<string> Errors = [];

    public static void Expect(bool ok, string problem)
    {
        if (!ok) Problems.Add(problem);
    }
}