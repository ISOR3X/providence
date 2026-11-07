using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;

public class PawnSection_Name() : SectionWorker<Pawn>("Name", SectionCategory.General)
{
    public override bool ShowFor(object obj) => obj is Pawn { Faction: not null, Name: not null };

    public override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            switch (t.Name)
            {
                case NameTriple triple:
                    {
                        b2.LabeledWidget("First", b3 => b3.Input(triple.First, t => SetName(first: t), 12, CharacterCardUtility.ValidNameRegex), onHover: r => TooltipHandler.TipRegionByKey(r, "FirstNameDesc"));
                        b2.LabeledWidget("Nick", b3 => b3.Input(triple.Nick, t => SetName(nick: t), 16, CharacterCardUtility.ValidNameRegex, disabled: triple.Nick == triple.First || triple.Nick == triple.Last), onHover: r => TooltipHandler.TipRegionByKey(r, "ShortIdentifierDesc"));
                        b2.LabeledWidget("Last", b3 => b3.Input(triple.Last, t => SetName(last: t), 12, CharacterCardUtility.ValidNameRegex), onHover: r => TooltipHandler.TipRegionByKey(r, "LastNameDesc"));
                        break;
                    }
                case NameSingle single:
                    b2.LabeledWidget("First", b3 => b3.Input(single.Name, txt => t.Name = new NameSingle(txt), 12, CharacterCardUtility.ValidNameRegex), onHover: r => TooltipHandler.TipRegionByKey(r, "FirstNameDesc"));
                    break;
                default:
                    b2.Text(t.Name.ToStringFull);
                    break;
            }

            if (t.story is { } story)
            {
                b2.LabeledWidget("Title", b3 => b3.Input(story.title ?? story.TitleDefault, txt => story.Title = txt, 16),
                    onHover: r => TooltipHandler.TipRegion(r, $"Overrides the title from the pawn's backstory ({story.TitleDefault}).\n\nLeave empty to use the backstory title."));
            }

            b2.Button("Name generator", icon: TexButton.Rename, variant: ComponentVariant.Soft, onClick: r =>
            {
                Messages.Message("Not implemented yet", MessageTypeDefOf.RejectInput);
            }, style: new Style { alignSelf = TaffyAlignItems.FlexStart, margin = new TaffyEdges(GenUI.GapSmall, 0f, 0f, 0f) });

        }, style: new Style
        {
            display = TaffyDisplay.Flex,
            flexDirection = TaffyFlexDirection.Column,
            flexWrap = TaffyFlexWrap.Wrap,
            gap = new TaffyAxes(Dimension.Px(GenUI.GapTiny))
        });

        return;

        /// <summary>
        /// Convenience setter for a name. Void inputs must write directly in order to work.
        /// </summary>
        void SetName(string? first = null, string? nick = null, string? last = null)
        {
            if (t.Name is not NameTriple current) return;
            var f = first ?? current.First;
            var n = nick ?? current.Nick;
            var l = last ?? current.Last;
            t.Name = new NameTriple(f, string.IsNullOrEmpty(n) ? f : n, l);
        }
    }
}
