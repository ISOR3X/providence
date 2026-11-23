using VSE.Passions;
using Verse;

namespace Providence.Compat.VSE;

/// <summary>
///     The passions of Vanilla Skills Expanded. It keeps vanilla's <c>Passion</c> enum but stores in it the index of a
///     <see cref="PassionDef" />, so what the editor offers is those defs, in the order VSE itself steps through them
///     (by how fast they learn).
/// </summary>
[RequiresMod("vanillaexpanded.skills")]
public sealed class VsePassions : IPassionProvider
{
    // Built on first use, when the defs and their indices exist; both stay the same until the game is restarted.
    public IReadOnlyList<PassionOption> Options => field ??=
    [
        .. PassionManager.Passions
            .OrderBy(def => def.learnRateFactor)
            // VSE draws "none" as a transparent texture, which in the editor is an empty button.
            .Select(def => new PassionOption(def.index, def.LabelCap.ToString(),
                def.index == 0 ? Widgets.PlaceholderIconTex : def.Icon))
    ];
}
