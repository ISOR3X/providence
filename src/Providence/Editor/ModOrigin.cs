using System.Reflection;
using Verse;

namespace Providence;

/// <summary>
///     Marks a section (or anything else found by reflection) that only makes sense with another mod: it is left out
///     altogether, never even created, when that mod is not active. This is the one place mod checks live, so a compat
///     section does not need one of its own.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class RequiresModAttribute(string packageId) : Attribute
{
    public string PackageId { get; } = packageId;

    internal static bool Satisfied(Type type)
    {
        return type.GetCustomAttributes(typeof(RequiresModAttribute), false)
            .Cast<RequiresModAttribute>().All(a => ModsConfig.IsActive(a.PackageId));
    }
}

/// <summary>Which mod a type came from, so an error can say whose code failed.</summary>
public static class ModOrigin
{
    private static readonly Dictionary<Assembly, string> Names = [];

    public static string Of(Type type)
    {
        var assembly = type.Assembly;
        if (Names.TryGetValue(assembly, out var name)) return name;

        name = LoadedModManager.RunningModsListForReading
                   .FirstOrDefault(m => m.assemblies.loadedAssemblies.Contains(assembly))?.Name ??
               assembly.GetName().Name ?? "unknown mod";
        return Names[assembly] = name;
    }
}