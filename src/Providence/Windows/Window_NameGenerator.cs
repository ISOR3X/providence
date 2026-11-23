using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Generates a new name for a pawn. Generate only makes a candidate, shown under "New"; Apply puts it on the pawn
///     and closes the window, closing it any other way leaves the pawn's name alone.
/// </summary>
public class Window_NameGenerator(Pawn pawn, Window owner) : OwnedWindow(owner)
{
    private static bool _forceNoNick;
    private static bool _keepLastName;

    private readonly List<CultureDef> _allCultures = DefDatabase<CultureDef>.AllDefsListForReading;
    private readonly List<XenotypeDef> _allXenotypes = DefDatabase<XenotypeDef>.AllDefsListForReading;

    private Name? _generated;

    private CultureDef? _selectedCulture;
    private Gender _selectedGender = Gender.Male;
    private XenotypeDef? _selectedXenotype;

    public override Vector2 InitialSize => new(584, 250);
    protected override string Title => "Name generator";

    public override void DoWindowContents(UIBranch b)
    {
        _selectedCulture ??= pawn.Faction?.ideos?.PrimaryCulture;

        b.Div(b1 =>
        {
            b1.Div(DrawWidgets, style: Grid().Gap(1)
                .GridCols(TrackSizingFunction.MinMax(Dimension.Px(0f), Dimension.Fr()),
                    TrackSizingFunction.MinMax(Dimension.Px(0f), Dimension.Fr()))
                .GapX(4).AlignContent(TaffyAlignContent.FlexStart).Flex1().MinH(0));

            b1.Div(b2 =>
            {
                b2.Div(b3 =>
                {
                    b3.Text($"Current: {pawn.Name.ToStringFull}".Colorize(ColoredText.SubtleGrayColor));
                    b3.Text($"New: {_generated?.ToStringFull ?? "None".Colorize(ColoredText.SubtleGrayColor)}");
                }, style: Box().Block().SelfEnd().W(60).Mt(2));
                b2.Div(b3 =>
                {
                    b3.Button("Cancel", size: ComponentSize.Large, onClick: _ => Generate(),
                        style: Box().Px(6).MarginRight(Dimension.Auto()));
                    b3.Button("Generate", size: ComponentSize.Large, onClick: _ => Generate(),
                        style: Box().W(38).Px(0));
                    b3.Button("Apply", size: ComponentSize.Large, disabled: _generated == null, onClick: _ =>
                    {
                        if (_generated == null) return;
                        pawn.Name = _generated;
                        Close();
                    }, style: Box().Px(6));
                }, style: Row().Gap(1).WFull());
            }, style: Column().WFull());
        }, style: Column().Gap(1).Flex1().MinH(0));
    }

    private void DrawWidgets(UIBranch b)
    {
        b.LabeledWidget("Culture",
            b3 => b3.Button(_selectedCulture?.LabelCap ?? "None",
                onClick: r =>
                {
                    Find.WindowStack.Add(new FloatMenu([
                        .. _allCultures.Select(c => new FloatMenuOption(c.LabelCap, () => _selectedCulture = c))
                    ]));
                }, style: Box().Flex1()));

        if (ModsConfig.BiotechActive)
            b.LabeledWidget("Xenotype", b3 => b3.Button(_selectedXenotype?.LabelCap ?? "None", onClick: r =>
            {
                Find.WindowStack.Add(new FloatMenu(
                [
                    .. _allXenotypes.Select(x => new FloatMenuOption(x.LabelCap, () => _selectedXenotype = x)),
                    new FloatMenuOption("None", () => _selectedXenotype = null)
                ]));
            }, style: Box().Flex1()));

        b.LabeledWidget("Gender",
            b3 => b3.Button(_selectedGender.GetLabel().CapitalizeFirst(),
                onClick: r =>
                {
                    Find.WindowStack.Add(new FloatMenu([
                        .. new List<Gender> { Gender.Male, Gender.Female }.Select(g =>
                            new FloatMenuOption(g.GetLabel().CapitalizeFirst(), () => _selectedGender = g))
                    ]));
                }, style: Box().Flex1()));

        b.LabeledWidget("Keep last name",
            b3 => b3.Checkbox(_keepLastName, v => _keepLastName = v, style: Box().MarginLeft(Dimension.Auto())),
            labelWidth: 150f);
        b.LabeledWidget("Force no nickname",
            b3 => b3.Checkbox(_forceNoNick, v => _forceNoNick = v, style: Box().MarginLeft(Dimension.Auto())),
            labelWidth: 150f);
    }

    private void Generate()
    {
        string? lastName = null;
        if (_keepLastName && pawn.Name is NameTriple triple) lastName = triple.Last;
        _generated = PawnBioAndNameGenerator.GenerateFullPawnName(pawn.def,
            pawn.kindDef.GetNameMaker(pawn.gender), pawn.story,
            _selectedXenotype, pawn.RaceProps.GetNameGenerator(_selectedGender),
            _selectedCulture, pawn.IsCreepJoiner, _selectedGender,
            pawn.RaceProps.nameCategory, lastName, _forceNoNick);
    }
}