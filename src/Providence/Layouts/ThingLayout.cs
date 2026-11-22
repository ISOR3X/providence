using Verse;
using Void;
using Void.Native;
using static Void.Styles;

namespace Providence;

public class ThingLayout : ObjectLayout<Thing>
{
    /// <summary>Where sections of mods can go on a thing.</summary>
    public static class Slots
    {
        /// <summary>The grid of small labeled widgets (stack count, ...) under Basic; a section there is one cell.</summary>
        public static readonly Slot<Thing> Basic = new("providence.thing.basic", SectionCategory.General);
    }

    private static readonly LayoutNode General = LayoutBuilder.Build(b =>
    {
        b.Group("Info", b2 =>
        {
            b2.Sec<ThingSection_Preview>();
            b2.Div(b3 =>
            {
                b3.Sec<ThingSection_GeneratedName>();
                b3.Sec<ThingSection_HitPoints>();
                b3.Sec<ThingSection_Quality>();
            }, style: Column(GenUI.GapTiny).JustifyStart());
        }, style: Row(GenUI.GapLabel).ItemsStart());
        b.Group("Basic", b2 =>
        {
            b2.Sec<ThingSection_StackCount>();
            b2.Slot(Slots.Basic);
        }, style: AutoFit(240f));
        b.Group("Appearance", b2 =>
        {
            b2.Sec<ThingSection_Style>();
            b2.Sec<ThingSection_Material>();
            b2.Sec<ThingSection_Color>();
            b2.Sec<ThingSection_Tainted>();
        }, style: AutoFit(240f));
        b.Group<ThingSection_PersonaTraits>("Traits");
    });
    
    /// <summary>As many columns of at least <paramref name="min" /> as fit.</summary>
    private static Style AutoFit(float min)
    {
        return Grid(GenUI.GapTiny).GapX(GenUI.GapLabel).GridCols(TrackSizingFunction.AutoFit(min));
    }

    protected override LayoutNode? Arrange(SectionCategory category, Thing t)
    {
        if (category == SectionCategory.General) return General;
        return null;
    }
}