using Providence;
using RimWorld;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

public class ThingSection_Material() : ThingSection("Material")
{
    protected override bool Applies(Thing thing)
    {
        return thing.def.MadeFromStuff;
    }

    protected override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        b.FormField("Material", b2 => b2.SelectMenu(
            GenStuff.AllowedStuffsFor(t.def).OrderBy(s => CrumbInfo.Label(s)), t.Stuff,
            s => CrumbInfo.Label(s), s => SetStuff(t, s),
            icon: s => Widgets.GetIconFor(s), iconColor: s => s.uiIconColor, placeholder: "None",
            style: Box().W(180f)));
    }

    public static void OpenStuffChangeMenuFor(Thing thing)
    {
        Find.WindowStack.Add(new FloatMenu(GenStuff.AllowedStuffsFor(thing.def).Select(stuff =>
            new FloatMenuOption(CrumbInfo.Label(stuff), () => SetStuff(thing, stuff),
                Widgets.GetIconFor(stuff), stuff.uiIconColor)).ToList()));
    }

    private static void SetStuff(Thing thing, ThingDef stuff)
    {
        thing.SetStuffDirect(stuff);
        // Clothes and the like take their color from what they are made of.
        if (thing.TryGetComp<CompColorable>() != null) thing.SetColor(stuff.stuffProps.color);
        Refresh(thing);
    }
}