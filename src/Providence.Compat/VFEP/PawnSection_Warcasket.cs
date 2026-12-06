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

    private static readonly Part[] Slots =
    [
        new("Armor frame", d => d.isArmor),
        new("Shoulder pads", d => d.isShoulderPads),
        new("Helmet", d => d.isHelmet)
    ];

    // The label, so the tab stays when the pawn changes.
    private string _tab = Slots[0].Label;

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

        var slot = Slots.FirstOrDefault(s => s.Label == _tab) ?? Slots[0];

        b.Div(b2 =>
        {
            b2.PawnPortrait(pawn, Rot4.South, new Vector3(0f, 0f, 0.1f), 1.2f, true, true).W(212f).HFull();
            b2.Div(b3 =>
            {
                b3.Tabs(Slots, slot, s => s.Label, s => _tab = s.Label).Gap(GenUI.GapTiny).PB(12f);
                DrawGrid(b3, pawn, slot);
                DrawColor(b3, pawn, slot, ctx);
            }, style: Column(GenUI.GapTiny).MinW(0f).Flex1());
        }).Row().Gap(4f);

        b.Button("Remove warcasket", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => Remove(pawn), style: Box().SelfStart())
            .Tooltip(() =>
                "Takes off every piece and the trait that came with it, leaving the pawn well: no shellcasket, no surgery.");
    }

    private static void DrawGrid(UIBranch b, Pawn pawn, Part slot)
    {
        var current = slot.Worn(pawn)?.def;
        b.Div(b2 =>
            {
                foreach (var option in slot.Options())
                    b2.Div(draw: r => DrawTile(r, pawn, slot, option, option == current),
                            style: Box().W(TileSize).H(TileSize).FlexNone(), id: option.defName)
                        .OnClick(_ => Swap(pawn, slot, option))
                        .Tooltip(() => Describe(option));
            }, style: Row().FlexWrap().Gap(4f).H((TileSize + 4f) * 3 - 4f)
                .OverflowYAuto().JustifyStart().ItemsStart().AlignContent(TaffyAlignContent.FlexStart),
            id: "grid:" + slot.Label);
    }

    private static void DrawTile(Rect r, Pawn pawn, Part slot, WarcasketDef option, bool selected)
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
        var text = def.shortDescription;
        return text.NullOrEmpty() || text == "short desc"
            ? def.LabelCap.ToString()
            : def.LabelCap + "\n\n" + text;
    }

    private static void DrawColor(UIBranch b, Pawn pawn, Part slot, IEditorContext ctx)
    {
        var worn = Slots.Select(s => s.Worn(pawn)).ToList();
        if (slot.Worn(pawn) is { } piece)
            b.LabeledColorPicker("Color", piece.DrawColor, _ =>
            {
                ThingSection_Color.OpenThingColorPickerFor(piece, ctx);
                PortraitsCache.SetDirty(pawn);
            });

        // The frame, the shoulder pads and the helmet side by side: whether they match is seen at once.
        b.FormField("All parts", b2 =>
        {
            b2.Button("Change...", onClick: _ => OpenMenu(pawn, worn, ctx),
                style: Box().W(StandardComponentSize.ButtonWidth_Default - 24f - 4f));
            foreach (var each in worn)
                b2.ColorSwatch(each?.DrawColor ?? Color.clear,
                    style: Box().H(StandardComponentSize.ButtonHeight_Default)
                        .W(StandardComponentSize.ButtonHeight_Default));
        }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    private static void OpenMenu(Pawn pawn, List<Apparel_Warcasket?> worn, IEditorContext ctx)
    {
        var options = new List<FloatMenuOption>
        {
            new("Pick color (all parts)", () =>
            {
                var originals = worn.Select(w => w?.DrawColor).ToList();
                var start = worn.FirstOrDefault(w => w != null)?.DrawColor ?? Color.white;
                Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, start, c => SetAll(pawn, worn, c),
                    title: "Warcasket color", onPreview: c => SetAll(pawn, worn, c), onRevert: () =>
                    {
                        for (var i = 0; i < worn.Count; i++)
                            if (worn[i] != null && originals[i] is { } c)
                                SetColor(pawn, worn[i]!, c);
                    }));
            })
        };
        for (var i = 0; i < worn.Count; i++)
            if (worn[i] is { } from)
                options.Add(new FloatMenuOption("Match the " + Slots[i].Label.ToLower(),
                    () => SetAll(pawn, worn, from.DrawColor)));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static void SetAll(Pawn pawn, List<Apparel_Warcasket?> worn, Color color)
    {
        foreach (var piece in worn)
            if (piece != null)
                SetColor(pawn, piece, color);
    }

    private static void SetColor(Pawn pawn, Apparel_Warcasket piece, Color color)
    {
        piece.SetColor(color);
        pawn.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(pawn);
    }
    /// <summary>
    ///     Another piece in the slot, in the color of the one it replaces. Without the traits, which belong to putting
    ///     the frame on and taking it off, and the pawn already has them.
    /// </summary>
    private static void Swap(Pawn pawn, Part slot, WarcasketDef option)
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

    /// <summary>One of the three slots of a warcasket: what it is called, and which defs are of it.</summary>
    private sealed class Part(string label, Func<WarcasketDef, bool> isOf)
    {
        public string Label { get; } = label;


        public IEnumerable<WarcasketDef> Options()
        {
            return DefDatabase<WarcasketDef>.AllDefsListForReading.Where(isOf);
        }

        public Apparel_Warcasket? Worn(Pawn pawn)
        {
            return pawn.apparel.WornApparel.OfType<Apparel_Warcasket>().FirstOrDefault(a => isOf((WarcasketDef)a.def));
        }
    }
}
