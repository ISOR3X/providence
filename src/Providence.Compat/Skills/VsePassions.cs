using VSE.Passions;
using Verse;

namespace Providence.Compat.Skills;

/// <summary>
///     The passions of Vanilla Skills Expanded. It keeps vanilla's <c>Passion</c> enum but stores in it the index of a
///     <see cref="PassionDef" />, so what the editor offers is those defs, in the order VSE itself steps through them
///     (by how fast they learn).
/// </summary>
[RequiresMod("vanillaexpanded.skills")]
public sealed class VsePassions : IPassionProvider
{
    // Built on first use, when the defs and their indices exist; both stay the same until the game is restarted.
    private IReadOnlyList<PassionOption>? _options;

    public IReadOnlyList<PassionOption> Options => _options ??=
    [
        .. PassionManager.Passions
            .OrderBy(def => def.learnRateFactor)
            .Select(def => new PassionOption(def.index, def.LabelCap.ToString(), def.Icon))
    ];
}
