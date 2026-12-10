using Providence.Components;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence;

/// <summary>
///     What a pawn's body and head are like, all in one place: a preview on the left, and on the right a row of tabs
///     (<see cref="IAppearanceTab" />, so mods add their own) over a grid of tiles. Each tile is the pawn with that
///     option on it, and a click gives it to the pawn. The row scrolls sideways when the tabs do not fit.
/// </summary>
public class PawnSection_Styling() : SectionWorker<Pawn>("Styling")
{
    private const float TileSize = 92f;

    private static List<IAppearanceTab>? _tabs;

    // The label rather than the tab, which stays when a pawn does not have it and another is shown meanwhile.
    private string _tab = "";

    // Which way the preview faces. The tiles stay facing us.
    private Rot4 _rotation = Rot4.South;

    private static List<IAppearanceTab> AllTabs => _tabs ??=
    [
        .. ExtensionPoint<IAppearanceTab>.All.OrderBy(t => t.Order).ThenBy(t => t.Label)
    ];

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null, style: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        var tabs = AllTabs.Where(t => t.On(pawn)).ToList();
        if (tabs.Count == 0) return;

        var tab = tabs.FirstOrDefault(t => t.Label == _tab) ?? tabs[0];
        tab.Prepare(pawn);
        var preview = tab.Preview;
        // From the side the head sits forward of the body, so the views of the head follow it, or it leaves the frame.
        var offset = preview.Offset;
        if (preview != TabPreview.Body) offset.x += pawn.Drawer.renderer.BaseHeadOffsetAt(_rotation).x;

        b.Div(b2 =>
        {
            b2.Div(b3 =>
            {
                b3.PawnPortrait(pawn, _rotation, offset, preview.Zoom, false, preview.Clothes)
                    .W(212f).Flex1().MinH(0f);
                b3.Div(b4 =>
                {
                    // Named for the way the pawn turns to look: clockwise takes one facing us to facing left.
                    b4.Button("◀", onClick: _ => _rotation = _rotation.Rotated(RotationDirection.Clockwise),
                        variant: ComponentVariant.Ghost);
                    b4.Button("▶", onClick: _ => _rotation = _rotation.Rotated(RotationDirection.Counterclockwise),
                        variant: ComponentVariant.Ghost);
                }).Flex().JustifyBetween();
            }, style: Column(GenUI.GapTiny));
            b2.Div(b3 =>
            {
                b3.Tabs(tabs, tab, t => t.Label, t => _tab = t.Label).Shrink(0f).Gap(GenUI.GapTiny).OverflowXAuto()
                    .PB(12f);
                DrawGrid(b3, pawn, tab);
            }, style: Column(GenUI.GapTiny).MinW(0f).Flex1());
        }).Row().Gap(4f);
    }

    private static void DrawGrid(UIBranch b, Pawn pawn, IAppearanceTab tab)
    {
        var current = tab.Current(pawn);

        b.Div(b2 =>
            {
                foreach (var option in tab.Options(pawn))
                    b2.Div(draw: r => DrawTile(r, pawn, tab, option, option == current),
                            style: Box().W(TileSize).H(TileSize).FlexNone(), id: option.defName)
                        .OnClick(_ => tab.Set(pawn, option))
                        .Tooltip(() => tab.Tooltip(option));
            }, style: Row().FlexWrap().Gap(4f).H((TileSize + 4f) * 3 - 4f)
                .OverflowYAuto().JustifyStart().ItemsStart().AlignContent(TaffyAlignContent.FlexStart),
            id: "grid:" + tab.Label);
    }

    private static void DrawTile(Rect r, Pawn pawn, IAppearanceTab tab, Def option, bool selected)
    {
        Widgets.DrawLightHighlight(r);
        if (selected) Widgets.DrawHighlightSelected(r);
        Widgets.DrawHighlightIfMouseover(r);
        MouseoverSounds.DoRegion(r);
        tab.DrawTile(r, pawn, option);
    }
}