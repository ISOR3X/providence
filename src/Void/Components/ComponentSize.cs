namespace Void.Components;

public enum ComponentSize
{
    Small = -1,
    Default = 0,
    Large = 1
}

/// <summary>
///     The sizes the components share, in steps of <see cref="StyleBuilder.Spacing" /> so they can be passed straight
///     to the scale builders: <c>Box().H(Sizes.Control)</c>. A component of another <see cref="ComponentSize" />
///     takes the matching step from <see cref="ControlStep" />.
/// </summary>
public static class Sizes
{
    /// <summary>Height of a control (button, input, list row) of the default size.</summary>
    public const int Control = 8;

    public const int ControlSm = 5;
    public const int ControlLg = 10;

    /// <summary>Width of a button that is not given one.</summary>
    public const int ButtonWidth = 45;

    /// <summary>Width of a text input that is not given one.</summary>
    public const int InputWidth = 32;

    /// <summary>Width of the label next to a widget, and the wide variant of it, in pixels.</summary>
    public const float LabelWidth = 25 * StyleBuilder.Spacing;

    public const float LabelWidthLg = 35 * StyleBuilder.Spacing;

    /// <summary><see cref="Control" /> in pixels, for the places that need a plain number, such as default arguments.</summary>
    public const float ControlHeight = Control * StyleBuilder.Spacing;

    /// <summary>The height step of a control of this size.</summary>
    public static int ControlStep(this ComponentSize size)
    {
        return size switch
        {
            ComponentSize.Small => ControlSm,
            ComponentSize.Default => Control,
            ComponentSize.Large => ControlLg,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }

    /// <summary>The height of a control of this size.</summary>
    public static Style H(this Style s, ComponentSize size)
    {
        return s.H(size.ControlStep());
    }

    /// <summary>A square as high as a control of this size, such as an icon button or a swatch.</summary>
    public static Style Size(this Style s, ComponentSize size)
    {
        return s.Size(size.ControlStep());
    }
}
