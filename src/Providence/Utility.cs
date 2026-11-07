
using System.Text.RegularExpressions;
using Verse;

namespace Providence;

public static partial class Utility
{
    public static string ReadableDefName(this Def def)
    {
        var parts = def.defName.Split('_');
        var result = parts.Select(part => DefNameRegex().Replace(part, " ").ToLower());
        return string.Join(", ", result).CapitalizeFirst();
    }

    public static string ReadableCamelCase(this string text)
    {
        var result = CamelCaseRegex().Replace(text, " $1");
        return result.ToLower().CapitalizeFirst();
    }

    [GeneratedRegex(@"(?<=[a-z])(?=[A-Z])")]
    private static partial Regex DefNameRegex();

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex CamelCaseRegex();
}
