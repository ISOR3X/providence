namespace Void;

/// <summary>
///     A node as seen from C#: its key, which stays the same across frames as long as the node keeps its place.
/// </summary>
public readonly record struct UINode(ulong Key);
