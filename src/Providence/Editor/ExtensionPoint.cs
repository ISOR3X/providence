using Verse;

namespace Providence;

/// <summary>
///     The instances of every concrete class implementing <typeparamref name="T" /> (an interface or a base class), found
///     by reflection and created once on first use. This is how mods plug into Providence without it knowing them: a
///     class with <see cref="RequiresModAttribute" /> is left out, never even created, when its mod is not active, and
///     one that cannot be created (a compat class for a mod that changed, say) is logged with the mod it is from and
///     left out, not allowed to take the others with it. Classes need a parameterless constructor.
/// </summary>
public static class ExtensionPoint<T> where T : class
{
    private static List<T>? _all;

    /// <summary>Every instance, in no particular order; sort them if the order matters.</summary>
    public static IReadOnlyList<T> All => _all ??= Discover();

    /// <summary>
    ///     One of the instances, or null when there is none, for something only one can provide (a mod that
    ///     replaces what the editor does by default). With several, the choice between them is not defined.
    /// </summary>
    public static T? First => All.Count > 0 ? All[0] : null;

    private static List<T> Discover()
    {
        var found = new List<T>();
        foreach (var type in typeof(T).AllAssignableOfNonAbstract())
            try
            {
                if (!RequiresModAttribute.Satisfied(type)) continue;
                found.Add((T)Activator.CreateInstance(type)!);
            }
            catch (Exception e)
            {
                Log.Error($"[Providence] Could not create the {typeof(T).Name} {type.FullName} " +
                          $"(from {ModOrigin.Of(type)}), so it is left out:\n{e}");
            }

        return found;
    }
}
