namespace Providence;

/// <summary>
/// Stand-in editor target that is available without a loaded game (the editor opens on it from the main menu).
/// Sections for <see cref="MockObject"/> exist to try out widgets and components.
/// </summary>
public sealed class MockObject
{
    /// <summary>
    /// The editor only holds weak references to its targets, so this keeps the mock alive (and its test values between opens).
    /// </summary>
    public static readonly MockObject Instance = new();

    public string Text = "Hello";
    public string Short = "abc";
    public string Empty = "";
    public int Number = 5;
    public int Signed = 0;
    public int Clicks;
    public bool Active;

    public override string ToString() => "Mock object";
}
