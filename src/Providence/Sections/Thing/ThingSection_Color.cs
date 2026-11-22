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
        b.Div(row =>
        {
            row.ColorSwatch(t.DrawColor);
            row.Button("Change...", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => Open(t, ctx));
        }, style: Row(GenUI.GapSmall).ItemsCenter());
    }

    private static void Open(Thing thing, IEditorContext ctx)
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
