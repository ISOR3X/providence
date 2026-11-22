using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class ThingSection_Material() : ThingSection("Material")
{
    public override int Order => 40;

    protected override bool Applies(Thing thing)
    {
        return thing.def.MadeFromStuff;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var stuff = t.Stuff;
        b.LabeledWidget("Material", b2 => b2.Button(stuff != null ? CrumbInfo.Label(stuff) : "None",
            stuff != null ? Widgets.GetIconFor(stuff) : null, stuff?.uiIconColor,
            onClick: _ => OpenStuffChangeMenuFor(t), style: Box().Width(180f)));
    }

    public static void OpenStuffChangeMenuFor(Thing thing)
    {
        Find.WindowStack.Add(new FloatMenu(GenStuff.AllowedStuffsFor(thing.def).Select(stuff =>
            new FloatMenuOption(CrumbInfo.Label(stuff), () =>
            {
                thing.SetStuffDirect(stuff);
                // Clothes and the like take their color from what they are made of.
                if (thing.TryGetComp<CompColorable>() != null) thing.SetColor(stuff.stuffProps.color);
                Refresh(thing);
            }, Widgets.GetIconFor(stuff), stuff.uiIconColor)).ToList()));
    }
}
