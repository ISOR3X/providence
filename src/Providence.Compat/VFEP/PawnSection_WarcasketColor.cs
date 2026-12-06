using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using VFEPirates;
using Void;
using Void.Components;

namespace Providence.Compat.VFEP;

/// <summary>
///     The color of the warcasket the pawn is in, as one picker under <see cref="PawnSection_Warcasket" />: the swatch
///     is the armor frame's, and the menu picks a color for every part or for one, or makes the others match one.
/// </summary>
[RequiresMod("OskarPotocki.VFE.Pirates")]
public class PawnSection_WarcasketColor() : SlottedSectionWorker<Pawn>("Warcasket color")
{
    protected override Providence.Slot AttachTo => TabWorker.Of<PawnTab_Gear>().Bottom;

    // Right after the warcasket section.
    public override int Order => 101;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { apparel: not null, story: not null } p && p.kindDef.RaceProps.Humanlike &&
               p.IsWearingWarcasket();
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        var worn = WarcasketPart.All.Select(s => s.Worn(pawn)).ToList();
        // The frame is the first; a pawn without one shows the first piece it has.
        var shown = worn.FirstOrDefault(w => w != null)?.DrawColor ?? Color.white;
        b.LabeledColorPicker("Warcasket color", shown, _ => OpenMenu(pawn, worn, ctx));
    }

    private static void OpenMenu(Pawn pawn, List<Apparel_Warcasket?> worn, IEditorContext ctx)
    {
        var options = new List<FloatMenuOption>
        {
            new("Pick color (all parts)", () => Pick(pawn, worn, ctx, "Warcasket color", all: true, null))
        };
        for (var i = 0; i < worn.Count; i++)
        {
            if (worn[i] is not { } piece) continue;
            var part = WarcasketPart.All[i];
            options.Add(new FloatMenuOption($"Pick color ({part.Label.ToLower()})",
                () => Pick(pawn, worn, ctx, part.Label, all: false, piece)));
        }

        for (var i = 0; i < worn.Count; i++)
        {
            if (worn[i] is not { } piece) continue;
            options.Add(new FloatMenuOption($"Synchronize (prioritize {WarcasketPart.All[i].Label.ToLower()})",
                () => SetAll(pawn, worn, piece.DrawColor)));
        }

        Find.WindowStack.Add(new FloatMenu(options));
    }

    /// <param name="only">The one piece to color, or none for all of them (<paramref name="all" />).</param>
    private static void Pick(Pawn pawn, List<Apparel_Warcasket?> worn, IEditorContext ctx, string title, bool all,
        Apparel_Warcasket? only)
    {
        var originals = worn.Select(w => w?.DrawColor).ToList();
        var start = (only ?? worn.FirstOrDefault(w => w != null))?.DrawColor ?? Color.white;

        void Apply(Color color)
        {
            if (all) SetAll(pawn, worn, color);
            else SetColor(pawn, only!, color);
        }

        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, start, Apply, title: title, onPreview: Apply,
            onRevert: () =>
            {
                for (var i = 0; i < worn.Count; i++)
                    if (worn[i] != null && originals[i] is { } c)
                        SetColor(pawn, worn[i]!, c);
            }));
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
}
