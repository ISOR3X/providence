using Providence;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

public class ThingSection_Color() : ThingSection("Color")
{
    protected override bool Applies(Thing thing)
    {
        return thing.HasComp<CompColorable>();
    }

    protected override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var color = t.DrawColor;
        b.FormField("Color", b2 =>
        {
            b2.Button("Change...", onClick: _ => OpenThingColorPickerFor(t, ctx),
                style: Box().W(StandardComponentSize.ButtonWidth_Default - 24f - 4f));
            b2.ColorSwatch(color,
                style: Box().H(StandardComponentSize.ButtonHeight_Default)
                    .W(StandardComponentSize.ButtonHeight_Default));
        }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    public static void OpenThingColorPickerFor(Thing thing, IEditorContext ctx)
    {
        var original = thing.DrawColor;
        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, original, c => Set(thing, c),
            DefDatabase<ColorDef>.AllDefs.Select(d => d.color).ToList(), "Color",
            c => Set(thing, c), () => Set(thing, original)));
    }

    private static void Set(Thing thing, Color color)
    {
        thing.SetColor(color);
        Refresh(thing);
    }
}