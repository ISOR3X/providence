using Providence;
using Providence.Components;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>Honor (favor) with the empire, up to what the next title costs.</summary>
public class PawnSection_EmpireHonor() : SectionWorker<Pawn>("Honor", SectionCategory.General)
{
    public override int Order => 150;

    public override bool ShowFor(object obj)
    {
        // Type first: without a game (main menu, mock object) there is no faction manager to ask.
        return obj is Pawn { royalty: not null } && ModsConfig.RoyaltyActive && Faction.OfEmpire != null;
    }

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        var empire = Faction.OfEmpire;
        // No next title at the top rank, and no current one without a title: nothing to earn honor towards.
        var next = t.royalty.GetCurrentTitle(empire)?.GetNextTitle(empire);
        var disabled = next == null;
        var max = next?.favorCost ?? 0;
        b.LabeledWidget("Empire honor", b2 => b2.InputNumber(t.royalty.GetFavor(empire),
            v => t.royalty.SetFavor(empire, v, false), 0, max, disabled: disabled, style: Box().Width(StandardComponentSize.ButtonWidth_Default)), labelWidth: 140f);
    }
}
