using Verse;
using Void;

namespace Providence;

public abstract class OwnedWindow : DevWindow
{
    private readonly Window _owner;

    public OwnedWindow(Window owner)
    {
        _owner = owner;
        closeOnClickedOutside = true;
        absorbInputAroundWindow = true;
    }


    /// <summary>
    ///     window.absorbInputAroundWindow only works for click outside, while OwnedWindow also closes children when the parent
    ///     closes.
    /// </summary>
    public override void ExtraOnGUI()
    {
        base.ExtraOnGUI();
        if (_owner != null && !Find.WindowStack.IsOpen(_owner))
            Close(false);
    }
}
