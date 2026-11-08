namespace Providence;

/// <summary>
///     Stand-in editor target that is available without a loaded game (the editor opens on it from the main menu).
///     Sections for <see cref="MockObject" /> exist to try out widgets and components.
/// </summary>
public sealed class MockObject
{
    /// <summary>
    ///     The editor only holds weak references to its targets, so this keeps the mock alive (and its test values between
    ///     opens).
    /// </summary>
    public static readonly MockObject Instance = new();

    public bool Active;
    public int Clicks;
    public string Empty = "";
    public int Number = 5;
    public string Short = "abc";
    public int Signed = 0;

    public string Text = "Hello";

    public override string ToString()
    {
        return "Mock object";
    }
}