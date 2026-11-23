using VSE.Passions;
using Verse;

namespace Providence.Compat.Skills;

/// <summary>
///     The passions of Vanilla Skills Expanded. It keeps vanilla's <c>Passion</c> enum but stores in it the index of a
///     <see cref="PassionDef" />, so what the editor offers is those defs, in the order VSE itself steps through them
///     (by how fast they learn).
///     No lambda here takes a VSE type: the compiler keeps each in a static field, and the game reads the type of every
///     static field of every assembly at startup, which fails for one of a mod that is not there.
/// </summary>
[RequiresMod("vanillaexpanded.skills")]
public sealed class VsePassions : IPassionProvider
{
    // Built on first use, when the defs and their indices exist; both stay the same until the game is restarted.
    private IReadOnlyList<PassionOption>? _options;

    public IReadOnlyList<PassionOption> Options => _options ??= Build();

    private static List<PassionOption> Build()
    {
        var ranked = new List<(float Rate, PassionOption Option)>();
        foreach (var def in PassionManager.Passions)
            ranked.Add((def.learnRateFactor, new PassionOption(def.index, def.LabelCap.ToString(), def.Icon)));
        return [.. ranked.OrderBy(r => r.Rate).Select(r => r.Option)];
    }
}
