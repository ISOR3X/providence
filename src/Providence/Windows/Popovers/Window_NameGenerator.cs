using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>Generates a new name for a pawn.</summary>
public class Window_NameGenerator(Pawn pawn, Window owner) : OwnedWindow(owner)
{
    private static bool _forceNoNick;
    private static bool _keepLastName;

    private readonly List<CultureDef> _allCultures = DefDatabase<CultureDef>.AllDefsListForReading;
    private readonly List<XenotypeDef> _allXenotypes = DefDatabase<XenotypeDef>.AllDefsListForReading;

    private CultureDef? _selectedCulture;
    private Gender _selectedGender = Gender.Male;
    private XenotypeDef? _selectedXenotype;
    public override Vector2 InitialSize => new(500, 170);
    protected override string Title => "Name generator";

    protected override Style ContentStyle => Grid(GenUI.GapTiny)
        .GridCols(TrackSizingFunction.MinMax(Dimension.Px(0f), Dimension.Fr()),
            TrackSizingFunction.MinMax(Dimension.Px(0f), Dimension.Fr()))
        .GapX(GenUI.Gap);


    public override void DoWindowContents(UIBranch b)
    {
        _selectedCulture ??= pawn.Faction?.ideos?.PrimaryCulture;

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

        b.Div(b2 =>
        {
            b2.Text(pawn.Name.ToStringFull, Box().TextColor(ColoredText.SubtleGrayColor));
            b2.Button("Generate", onClick: _ =>
            {
                string? lastName = null;
                if (_keepLastName && pawn.Name is NameTriple triple) lastName = triple.Last;
                pawn.Name = PawnBioAndNameGenerator.GenerateFullPawnName(pawn.def,
                    pawn.kindDef.GetNameMaker(pawn.gender), pawn.story,
                    _selectedXenotype, pawn.RaceProps.GetNameGenerator(_selectedGender),
                    _selectedCulture, pawn.IsCreepJoiner, _selectedGender,
                    pawn.RaceProps.nameCategory, lastName, _forceNoNick);
            }, style: Box().Width(150f));
        }, style: Box().ColSpanFull().Flex().JustifyBetween().ItemsCenter());
    }
}