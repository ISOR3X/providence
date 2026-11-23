using Verse;

#pragma warning disable CS0414 // Field is assigned but its value is never used

namespace Void.Components;

public enum ComponentSize
{
    Small = -1,
    Default = 0,
    Large = 1
}

public static class StandardComponentSize
{
    public const float ButtonHeight_Default = 30f;
    public const float LabelSpacing_Default = 100f;
    public const float LabelSpacing_Large = 140f;

    public const float ButtonWidth_Default = 180f;
    public const float InputWidth_Default = 128f;
}