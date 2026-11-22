using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class ThingSection_Color() : ThingSection("Color")
{
    public override int Order => 50;

    protected override bool Applies(Thing thing)
    {
        return thing.HasComp<CompColorable>();
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var color = t.DrawColor;
        b.LabeledWidget("Color", b2 =>
        {
            b2.Button("Change...", onClick: _ => OpenThingColorPickerFor(t, ctx), style: Box().Width(StandardComponentSize.ButtonWidth_Default - 24f - 4f));
            b2.ColorSwatch(color, style: Box().Height(StandardComponentSize.ButtonHeight_Default).Width(StandardComponentSize.ButtonHeight_Default));
        }, labelWidth: StandardComponentSize.LabelSpacing_Large);
    }

    public static void OpenThingColorPickerFor(Thing thing, IEditorContext ctx)
    {
        var original = thing.DrawColor;
        Find.WindowStack.Add(new Window_ColorPicker(ctx.Window, original, c => Set(thing, c),
            DefDatabase<ColorDef>.AllDefs.Select(d => d.color).ToList(), "Color",
            onPreview: c => Set(thing, c), onRevert: () => Set(thing, original)));
    }

    private static void Set(Thing thing, Color color)
    {
        thing.SetColor(color);
        Refresh(thing);
    }
}
