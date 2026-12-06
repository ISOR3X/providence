using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using VFEPirates;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Providence.Compat.VFEP;

/// <summary>
///     The warcasket a pawn is entombed in: a button to entomb a pawn who is not in one, and for one who is, a preview
///     and a tab each for the armor frame, the shoulder pads and the helmet, over the pieces that fit that slot, with
///     the color of the piece under them. The pieces are swapped without the traits the frame comes with, so a pawn
///     stays entombed (as the mod's own customization window does); entombing and taking it off, without the
///     foundry, the welding or the surgery, change them.
///     Goes at the bottom of the pawn's Gear tab.
/// </summary>
[RequiresMod("OskarPotocki.VFE.Pirates")]
public class PawnSection_Warcasket() : SlottedSectionWorker<Pawn>("Warcasket")
{
    private const float TileSize = 92f;


    // The label, so the tab stays when the pawn changes.
    private string _tab = WarcasketPart.All[0].Label;

    protected override Providence.Slot AttachTo => TabWorker.Of<PawnTab_Gear>().Bottom;

    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { apparel: not null, story: not null } p && p.kindDef.RaceProps.Humanlike;
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        b.Heading(Label);

        if (!pawn.IsWearingWarcasket())
        {
            b.Button("Entomb in a warcasket", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                    onClick: _ => Entomb(pawn), style: Box().SelfStart())
                .Tooltip(() =>
                    "Puts the basic warcasket on the pawn, with the trait that comes with it, without the foundry. What the pawn wore is moved to its inventory, or dropped.");
            return;
        }

        var slot = WarcasketPart.All.FirstOrDefault(s => s.Label == _tab) ?? WarcasketPart.All[0];

        b.Div(b2 =>
        {
            b2.PawnPortrait(pawn, Rot4.South, new Vector3(0f, 0f, 0f), 1.1f).W(212f).HFull();
            b2.Div(b3 =>
            {
                b3.Tabs(WarcasketPart.All, slot, s => s.Label, s => _tab = s.Label).Gap(GenUI.GapTiny);
                DrawGrid(b3, pawn, slot);
            }, style: Column(GenUI.GapTiny).MinW(0f).Flex1());
        }).Row().Gap(4f);

        b.Button("Remove warcasket", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => Remove(pawn), style: Box().SelfStart())
            .Tooltip(() =>
                "Takes off every piece and the trait that came with it, leaving the pawn well: no shellcasket, no surgery.");
    }

    private static void DrawGrid(UIBranch b, Pawn pawn, WarcasketPart slot)
    {
        var current = slot.Worn(pawn)?.def;
        b.Div(b2 =>
            {
                foreach (var option in slot.Options())
                {
                    var o = option;
                    b2.Div(tile =>
                            {
                                // Takes its own clicks, so the tile is not picked by it.
                                tile.Button(icon: TexButton.Info, variant: ComponentVariant.Ghost,
                                        size: ComponentSize.Small,
                                        onClick: _ => Find.WindowStack.Add(new Dialog_InfoCard(o)),
                                        style: Box().Absolute().Top(2f).Right(2f), id: "info")
                                    .Tooltip(() => "DefInfoTip".Translate());
                            }, r => DrawTile(r, pawn, slot, o, o == current),
                            style: Box().W(TileSize).H(TileSize).FlexNone(), id: o.defName)
                        .OnClick(_ => Swap(pawn, slot, o))
                        .Tooltip(() => Describe(o));
                }
            }, style: Row().FlexWrap().Gap(4f).H((TileSize + 4f) * 2 - 4f)
                .OverflowYAuto().JustifyStart().ItemsStart().AlignContent(TaffyAlignContent.FlexStart),
            id: "grid:" + slot.Label);
    }

    private static void DrawTile(Rect r, Pawn pawn, WarcasketPart slot, WarcasketDef option, bool selected)
    {
        Widgets.DrawLightHighlight(r);
        if (selected) Widgets.DrawHighlightSelected(r);
        Widgets.DrawHighlightIfMouseover(r);
        MouseoverSounds.DoRegion(r);
        // In the color the piece has now, as it will be after a click.
        var color = slot.Worn(pawn)?.DrawColor ?? Color.white;
        Widgets.ThingIcon(r.ContractedBy(6f), option, null, null, 1f, color);
    }

    /// <summary>The name and what the mod says of the piece, over its tile.</summary>
    private static string Describe(WarcasketDef def)
    {
        var text = def.LabelCap.ToString().Colorize(ColoredText.TipSectionTitleColor);
        if (!def.shortDescription.NullOrEmpty() && def.shortDescription != "short desc")
            text += "\n\n" + def.shortDescription;
        return text;
    }

    /// <summary>
    ///     Another piece in the slot, in the color of the one it replaces. Without the traits, which belong to putting
    ///     the frame on and taking it off, and the pawn already has them.
    /// </summary>
    private static void Swap(Pawn pawn, WarcasketPart slot, WarcasketDef option)
    {
        var old = slot.Worn(pawn);
        if (old?.def == option) return;

        WarcasketUtility.WithoutApparelTraits(() =>
        {
            if (old != null)
            {
                pawn.apparel.Remove(old);
                old.Destroy();
            }

            var piece = (Apparel)ThingMaker.MakeThing(option);
            if (old != null) piece.SetColor(old.DrawColor);
            pawn.apparel.Wear(piece, false, true);
        });
        PortraitsCache.SetDirty(pawn);
    }

    /// <summary>
    ///     The basic warcasket, put on the way the foundry does when the welding is done: with the traits, which is what
    ///     makes the pawn entombed.
    /// </summary>
    private static void Entomb(Pawn pawn)
    {
        // What it covers, and the rest as the mod's own job has it: everything the pawn wore is taken off.
        WarcasketUtility.WithoutApparelTraits(() =>
        {
            foreach (var apparel in pawn.apparel.WornApparel.ToList())
            {
                pawn.apparel.Remove(apparel);
                if (pawn.Spawned && GenPlace.TryPlaceThing(apparel, pawn.Position, pawn.Map, ThingPlaceMode.Near))
                    continue;
                if (!pawn.inventory.innerContainer.TryAdd(apparel)) apparel.Destroy();
            }
        });

        new WarcasketProject(pawn, VFEP_DefOf.VFEP_Warcasket_Warcasket, VFEP_DefOf.VFEP_WarcasketShoulders_Warcasket,
            VFEP_DefOf.VFEP_WarcasketHelmet_Warcasket).ApplyOn(pawn);
        PortraitsCache.SetDirty(pawn);
    }

    private static void Remove(Pawn pawn)
    {
        WarcasketUtility.WithoutApparelTraits(() =>
        {
            foreach (var apparel in pawn.apparel.WornApparel.OfType<Apparel_Warcasket>().ToList())
            {
                pawn.apparel.Remove(apparel);
                apparel.Destroy();
            }
        });

        if (pawn.story?.traits is { } traits)
            foreach (var def in new[] { VFEP_DefOf.VFEP_WarcasketTrait, VFEP_DefOf.VFEP_Shellcasket })
                if (traits.GetTrait(def) is { } trait)
                    traits.RemoveTrait(trait);
        PortraitsCache.SetDirty(pawn);
    }
}
