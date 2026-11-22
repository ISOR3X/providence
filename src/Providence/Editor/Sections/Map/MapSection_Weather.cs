using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

public class MapSection_Weather() : SectionWorker<Map>("Weather", SectionCategory.General)
{
    public override int Order => 10;

    public override bool ShowFor(object obj)
    {
        return obj is Map;
    }

    public override void DrawSectionContents(UIBranch b, Map t, IEditorContext ctx)
    {
        var manager = t.weatherManager;
        b.LabeledWidget("Weather", b2 => b2.Button(CrumbInfo.Label(manager.curWeather), onHover: r =>
            TooltipHandler.TipRegion(r, manager.curWeather.description),
            onClick: _ => Find.WindowStack.Add(new FloatMenu(DefDatabase<WeatherDef>.AllDefs
                .OrderBy(def => def.label).Select(def => new FloatMenuOption(CrumbInfo.Label(def),
                    () => manager.TransitionTo(def))).ToList())),
            style: Box().Width(180f)));
    }
}
