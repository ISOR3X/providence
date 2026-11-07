using Verse;
using Void;

namespace Providence;

public abstract class OwnedWindow(Window? owner) : DevWindow
{
    /// <summary>
    ///     window.absorbInputAroundWindow only works for click outside, while OwnedWindow also closes children when the parent
    ///     closes.
    /// </summary>
    public override void ExtraOnGUI()
    {
        base.ExtraOnGUI();
        if (owner != null && !Find.WindowStack.IsOpen(owner))
            Close(false);
    }
}
