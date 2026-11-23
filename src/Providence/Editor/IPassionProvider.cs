using UnityEngine;

namespace Providence;

/// <summary>
///     One passion a skill can have. <see cref="Value" /> is what is stored in <c>SkillRecord.passion</c>: the vanilla
///     enum holds more than its three named values when a mod extends what a passion is.
/// </summary>
public sealed record PassionOption(int Value, string Label, Texture2D Icon);

/// <summary>
///     Tells the editor which passions exist, for a mod that adds its own. Without one the editor offers the three of
///     vanilla. A class implementing this is found like a section (see <see cref="ExtensionPoint{T}" />, with
///     <see cref="RequiresModAttribute" /> to say which mod it is for), and only one provider is used.
/// </summary>
public interface IPassionProvider
{
    /// <summary>
    ///     Every passion, in the order they are cycled through. Includes the ones vanilla has (none, interested,
    ///     burning) if the mod changes what they look like.
    /// </summary>
    IReadOnlyList<PassionOption> Options { get; }
}
