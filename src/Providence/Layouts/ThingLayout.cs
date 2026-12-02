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

    private static readonly Style InfoStyle = Row(GenUI.GapLabel).ItemsStart();
    private static readonly Style DetailStyle = Column(GenUI.GapTiny).JustifyStart();

    /// <summary>As many columns as fit.</summary>
    private static readonly Style AutoFit = Grid(GenUI.GapTiny).GapX(GenUI.GapLabel)
        .GridCols(TrackSizingFunction.AutoFit(240f));

    protected override Action<LayoutBranch>? Arrange(SectionCategory category, Thing t)
    {
        if (category == SectionCategory.General) return General;
        return null;
    }

    private static void General(LayoutBranch b)
    {
        b.Group("Info", b2 =>
        {
            b2.Section<ThingSection_Preview>();
            b2.Region(b3 =>
            {
                b3.Section<ThingSection_GeneratedName>();
                b3.Section<ThingSection_HitPoints>();
                b3.Section<ThingSection_Quality>();
            }, DetailStyle);
        }, InfoStyle);

        b.Group("Basic", b2 =>
        {
            b2.Section<ThingSection_StackCount>();
            b2.Slot(Slots.Basic);
        }, AutoFit);

        b.Group("Appearance", b2 =>
        {
            b2.Section<ThingSection_Style>();
            b2.Section<ThingSection_Material>();
            b2.Section<ThingSection_Color>();
            b2.Section<ThingSection_Tainted>();
        }, AutoFit);

        b.Group<ThingSection_PersonaTraits>("Traits");
    }
}
