using Providence;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

public class PawnSection_Name() : SectionWorker<Pawn>("Name")
{
    public override bool ShowFor(object obj)
    {
        return obj is Pawn { Faction: not null, Name: not null };
    }

    protected override void DrawSectionContents(UIBranch b, Pawn t, IEditorContext ctx)
    {
        b.Div(b2 =>
        {
            b2.Div(b3 =>
            {
                switch (t.Name)
                {
                    case NameTriple triple:
                    {
                        b3.FormField("First name",
                                b4 => b4.Input(triple.First, v => SetName(v), 12, CharacterCardUtility.ValidNameRegex,
                                    style: InputStyle()),
                                labelWidth: StandardComponentSize.LabelSpacing_Large)
                            .OnHover(Widgets.DrawHighlight).Tooltip(() => "FirstNameDesc".Translate());
                        b3.FormField("Nickname",
                                b4 => b4.Input(triple.NickSet ? triple.Nick : "", v => SetName(nick: v), 16,
                                    CharacterCardUtility.ValidNameRegex, triple.Nick, style: InputStyle()),
                                labelWidth: StandardComponentSize.LabelSpacing_Large)
                            .OnHover(Widgets.DrawHighlight).Tooltip(() => "ShortIdentifierDesc".Translate());
                        b3.FormField("Last name",
                                b4 => b4.Input(triple.Last, v => SetName(last: v), 12,
                                    CharacterCardUtility.ValidNameRegex,
                                    style: InputStyle()),
                                labelWidth: StandardComponentSize.LabelSpacing_Large)
                            .OnHover(Widgets.DrawHighlight).Tooltip(() => "LastNameDesc".Translate());
                        break;
                    }
                    case NameSingle single:
                        b3.FormField("First name",
                                b4 => b4.Input(single.Name, v => t.Name = new NameSingle(v), 12,
                                    CharacterCardUtility.ValidNameRegex, style: InputStyle()),
                                labelWidth: StandardComponentSize.LabelSpacing_Large)
                            .OnHover(Widgets.DrawHighlight).Tooltip(() => "FirstNameDesc".Translate());
                        break;
                    default:
                        b3.Text(t.Name.ToStringFull);
                        break;
                }
            }, style: Column(GenUI.GapTiny));

            if (t.story is { } story)
                b2.FormField("Title",
                    b3 => b3.Input(story.title ?? "", txt => story.Title = txt, 16, placeholder: story.TitleCap,
                        style: InputStyle()), labelWidth: StandardComponentSize.LabelSpacing_Large);
        }, style: Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(240f)).ItemsStart());
        b.Button("Name generator...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
            onClick: r => { Find.WindowStack.Add(new Window_NameGenerator(t, ctx.Window)); },
            style: Box().SelfStart().MT(GenUI.GapSmall));

        return;

        static Style InputStyle()
        {
            return Box().W(StandardComponentSize.ButtonWidth_Default);
        }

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