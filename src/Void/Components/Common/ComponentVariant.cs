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
///     The colors of one variant, color and disabled state of a component.
/// </summary>
/// <param name="Background">
///     Behind the content. A tint for the texture when Solid, a fill when Soft, and nothing when Ghost.
/// </param>
/// <param name="Hover"><paramref name="Background" /> while the mouse is over it.</param>
/// <param name="Text">Text and icons. It is fixed when the UI is built, so it can't follow hover.</param>
public readonly record struct ComponentSurface(Color Background, Color Hover, Color Text);

/// <summary>
///     Colors and draws the background of a component for each <see cref="ComponentVariant" /> and
///     <see cref="ComponentColor" />, so that components don't branch on them themselves.
/// </summary>
public static class ComponentVariantExtension
{
    private const float SoftAlpha = 0.1f;
    private const float SoftHoverAlpha = 0.2f;
    private const float SoftDisabledAlpha = 0.05f;
    private const float DisabledTextAlpha = 0.5f;
    private static readonly Color SolidDisabledShade = Color.black with { a = 0.25f };

    public static ComponentSurface Surface(this ComponentVariant variant, ComponentColor color, bool disabled)
    {
        var accent = color.ToColor();
        var surface = variant switch
        {
            ComponentVariant.Solid => new ComponentSurface(accent, accent, accent),
            // Primary is the neutral one: it keeps the blue-ish chip of the FrameProfiler GUI style.
            ComponentVariant.Soft when color == ComponentColor.Primary =>
                new ComponentSurface(ProfilerGui.ChipBackground, ProfilerGui.ChipHover, ProfilerGui.TextDim),
            ComponentVariant.Soft => new ComponentSurface(accent with { a = SoftAlpha },
                accent with { a = SoftHoverAlpha }, accent),
            ComponentVariant.Ghost => new ComponentSurface(Color.clear, accent, accent),
            _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, null)
        };
        if (!disabled) return surface;

        // A disabled component does not react to the mouse, so both backgrounds are the same.
        var background = variant == ComponentVariant.Soft
            ? surface.Background with { a = SoftDisabledAlpha }
            : surface.Background;
        return new ComponentSurface(background, background,
            surface.Text with { a = surface.Text.a * DisabledTextAlpha });
    }

    /// <summary>
    ///     The sunken, bordered background that a group of buttons of this variant sits in, like the segments of the
    ///     frame profiler. Only Soft has one; the others draw nothing.
    /// </summary>
    public static void DrawTrack(this ComponentVariant variant, Rect rect)
    {
        if (variant != ComponentVariant.Soft) return;
        Widgets.DrawBoxSolid(rect, ProfilerGui.Divider);
        Widgets.DrawBoxSolid(rect.ContractedBy(1f), ProfilerGui.SunkenBackground);
    }

    public static void Draw(this ComponentVariant variant, Rect rect, ComponentColor color, bool disabled)
    {
        var hovered = !disabled && Mouse.IsOver(rect);
        var surface = variant.Surface(color, disabled);
        var background = hovered ? surface.Hover : surface.Background;

        switch (variant)
        {
            // The game's button, like Widgets.DrawButtonGraphic, but with no hover state while disabled.
            case ComponentVariant.Solid:
                var atlas = Widgets.ButtonBGAtlas;
                if (hovered)
                    atlas = Input.GetMouseButton(0)
                        ? Widgets.ButtonBGAtlasClick
                        : Widgets.ButtonBGAtlasMouseover;

                // The atlas is drawn in the current GUI.color, which is how it gets tinted.
                using (new GUIColor(background))
                {
                    Widgets.DrawAtlas(rect, atlas);
                }

                if (disabled) Widgets.DrawBoxSolid(rect, SolidDisabledShade);
                break;
            // A flat chip like ProfilerGui.Chip.
            case ComponentVariant.Soft:
                Widgets.DrawBoxSolid(rect, background);
                break;
            case ComponentVariant.Ghost:
                if (hovered)
                    using (new GUIColor(background))
                    {
                        Widgets.DrawHighlight(rect);
                    }

                break;
        }
    }
}