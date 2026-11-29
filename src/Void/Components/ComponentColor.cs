using UnityEngine;

namespace Void.Components;

public enum ComponentColor
{
    Error = -2,
    Warning = -1,
    Primary = 0,
    Info = 1,
    Success = 2
}

public static class ComponentColorExtension
{
    /// <summary>
    ///     The one color behind a <see cref="ComponentColor" />, for text and icons as well as to multiply a widget
    ///     texture with (<c>GUI.color</c>). <see cref="ComponentVariantExtension" /> decides how a component uses it.
    /// </summary>
    public static Color ToColor(this ComponentColor color)
    {
        return color switch
        {
            ComponentColor.Primary => Color.white,
            ComponentColor.Success => Colors.Success,
            ComponentColor.Info => Colors.Info,
            ComponentColor.Warning => Colors.Warning,
            ComponentColor.Error => Colors.Error,
            _ => throw new ArgumentOutOfRangeException(nameof(color), color, null)
        };
    }
}