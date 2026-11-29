using RimWorld;
using UnityEngine;
using Verse;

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
    ///     Color to multiply a widget texture with (<c>GUI.color</c>).
    /// </summary>
    public static Color Foreground(this ComponentColor color)
    {
        return color switch
        {
            ComponentColor.Primary => Color.white,
            ComponentColor.Info => FactionRelationKind.Neutral.GetColor(),
            ComponentColor.Success => ColorLibrary.LightGreen,
            ComponentColor.Warning => ColorLibrary.LightOrange,
            // Vanilla has no named constant for this: Dialog_MessageBox hardcodes it for destructive buttons.
            ComponentColor.Error => new Color(1f, 0.3f, 0.35f),
            _ => throw new ArgumentOutOfRangeException(nameof(color), color, null)
        };
    }

    /// <summary>
    ///     Color for text and icons, using the vanilla colors that are readable on a dark background.
    /// </summary>
    public static Color Text(this ComponentColor color)
    {
        return color switch
        {
            ComponentColor.Success =>new Color(0, 220f/255f, 130f/255f),
            ComponentColor.Info => new Color(81f/255f, 162f/255f, 255f/255f),
            ComponentColor.Warning => new Color(253f/255f, 199/255f, 0),
            ComponentColor.Error => new Color(255f/255f, 100f/255f, 103f/255f),
            _ => color.Foreground()
        };
    }
}