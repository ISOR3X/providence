using FacialAnimation;
using RimWorld;
using UnityEngine;
using Verse;

namespace Providence.Compat.FA;

/// <summary>
///     The two eye colors of a pawn, by the side each is on when the pawn is seen from the front, and the menu that
///     changes them.
/// </summary>
internal static class EyeColors
{
    public static Color Left(EyeballControllerComp eyes)
    {
        return FirstIsLeft ? eyes.FaceColor : eyes.FaceSecondColor;
    }

    public static Color Right(EyeballControllerComp eyes)
    {
        return FirstIsLeft ? eyes.FaceSecondColor : eyes.FaceColor;
    }

    // The mod's two colors trade places with its "switch left and right eyes" setting, which is on by default.
    private static bool FirstIsLeft => FacialAnimationMod.Settings.SwitchLeftAndRightEyes;

    public static void OpenMenu(Pawn pawn, EyeballControllerComp eyes, IEditorContext ctx)
    {
        Find.WindowStack.Add(new FloatMenu(
        [
            new FloatMenuOption("Pick color (both)",
                () => Pick(pawn, eyes, ctx, "Eye color", Left(eyes), c => (c, c))),
            new FloatMenuOption("Pick color (left)",
                () => Pick(pawn, eyes, ctx, "Left eye color", Left(eyes), c => (c, Right(eyes)))),
            new FloatMenuOption("Pick color (right)",
                () => Pick(pawn, eyes, ctx, "Right eye color", Right(eyes), c => (Left(eyes), c))),
            new FloatMenuOption("Synchronize (prioritize left)",
                () => Set(pawn, eyes, Left(eyes), Left(eyes))),
            new FloatMenuOption("Synchronize (prioritize right)",
                () => Set(pawn, eyes, Right(eyes), Right(eyes))),
            new FloatMenuOption("Swap", () => Set(pawn, eyes, Right(eyes), Left(eyes)))
        ]));
    }

    /// <param name="with">The left and right colors with the picked one in its place.</param>
    private static void Pick(Pawn pawn, EyeballControllerComp eyes, IEditorContext ctx, string title, Color current,
        Func<Color, (Color Left, Color Right)> with)
    {
        var (left, right) = (Left(eyes), Right(eyes));

        void Apply(Color color)
        {
            var colors = with(color);
            Set(pawn, eyes, colors.Left, colors.Right);
        }

        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, current, Apply, title: title, onPreview: Apply,
            onRevert: () => Set(pawn, eyes, left, right)));
    }

    private static void Set(Pawn pawn, EyeballControllerComp eyes, Color left, Color right)
    {
        if (left == Left(eyes) && right == Right(eyes)) return;
        eyes.FaceColor = FirstIsLeft ? left : right;
        eyes.FaceSecondColor = FirstIsLeft ? right : left;
        // The comp reloads its textures when the render nodes are made again.
        pawn.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(pawn);
    }
}
