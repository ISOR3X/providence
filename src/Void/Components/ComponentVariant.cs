using UnityEngine;
using Verse;
using Verse.ProfilerUI;

namespace Void.Components;

public enum ComponentVariant
{
    Solid = 0,
    Soft = 1,
    Ghost = 2
}

/// <summary>
///     Draws the background of a component for each <see cref="ComponentVariant" /> and <see cref="ComponentColor" />,
///     so that components don't branch on them themselves. Only the Solid look differs per component (a button atlas,
///     a text field texture, ...), so a component supplies that as a <see cref="SolidPainter" />.
/// </summary>
public static class ComponentVariantExtension
{
    /// <summary>
    ///     Draws the Solid background of one kind of component. Called with <c>GUI.color</c> set to the tint, so the
    ///     texture it draws is tinted without it having to know about colors.
    /// </summary>
    public delegate void SolidPainter(Rect rect, bool hovered);

    /// <param name="solid">Prefer a static method group: a lambda that captures state allocates every frame.</param>
    public static void Draw(this ComponentVariant variant, Rect rect, ComponentColor color, bool disabled,
        SolidPainter solid)
    {
        var hovered = !disabled && Mouse.IsOver(rect);

        switch (variant)
        {
            case ComponentVariant.Solid:
                using (new GUIColor(color.Foreground()))
                {
                    solid(rect, hovered);
                }

                if (disabled) Widgets.DrawBoxSolid(rect, Color.black with { a = 0.25f });
                break;
            // A flat chip like ProfilerGui.Chip.
            case ComponentVariant.Soft:
                Widgets.DrawBoxSolid(rect, hovered ? ProfilerGui.ChipHover : ProfilerGui.ChipBackground);
                break;
            case ComponentVariant.Ghost:
                if (hovered)
                    using (new GUIColor(color.Foreground()))
                    {
                        Widgets.DrawHighlightIfMouseover(rect);
                    }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(variant), variant, null);
        }
    }

    /// <summary>
    ///     Color of the text and icon on top of the surface. It is fixed when the UI is built, so it can't follow hover.
    /// </summary>
    public static Color TextColor(this ComponentVariant variant, ComponentColor color, bool disabled)
    {
        if (variant != ComponentVariant.Soft && !disabled) return color.Text();
        if (disabled && variant != ComponentVariant.Solid) return ProfilerGui.TextFaint;
        return color == ComponentColor.Primary ? ProfilerGui.TextDim : color.Text();
    }
}