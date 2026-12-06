using Verse;
using Void;
using static Void.Styles;

namespace Providence;

/// <summary>The General tab of a thing that is not a pawn.</summary>
public class ThingTab_General() : TabWorker<Thing>("general", "General")
{
    /// <summary>The grid of small labeled widgets (stack count, ...) under Basic; a section there is one cell.</summary>
    public static readonly Slot<Thing> Basic = new("providence.thing.basic");

    private static readonly Style InfoStyle = Row(GenUI.GapLabel).ItemsStart();
    private static readonly Style DetailStyle = Column(GenUI.GapTiny).JustifyStart();

    private static readonly Style AutoFit = LayoutStyles.AutoFit(240f);

    protected override bool AppliesTo(object target)
    {
        return target is Thing and not Pawn;
    }

    protected override void Describe(LayoutContainer b)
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
            b2.Slot(Basic);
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
