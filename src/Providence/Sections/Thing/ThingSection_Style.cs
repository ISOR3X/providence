using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>The ideology styles a def can have (a different look for the same thing).</summary>
public class ThingSection_Style() : ThingSection("Style")
{
    public override int Order => 60;

    private static Dictionary<ThingDef, List<ThingStyleDef>>? _styles;

    // Not built at startup: the defs are not all there yet.
    private static Dictionary<ThingDef, List<ThingStyleDef>> Styles => _styles ??= DefDatabase<StyleCategoryDef>
        .AllDefs.SelectMany(c => c.thingDefStyles).GroupBy(s => s.ThingDef)
        .ToDictionary(g => g.Key, g => g.Select(s => s.StyleDef).Distinct().ToList());

    protected override bool Applies(Thing thing)
    {
        return ModsConfig.IdeologyActive && Styles.ContainsKey(thing.def);
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var current = t.GetStyleDef();
        b.LabeledWidget("Style", b2 => b2.Button(Name(current), onClick: _ => OpenMenu(t),
            style: Box().Width(180f)));
    }

    // A style is named after the category it belongs to; the style itself has no label.
    private static string Name(ThingStyleDef? style)
    {
        return style?.Category != null ? CrumbInfo.Label(style.Category) : "None";
    }

    private static void OpenMenu(Thing thing)
    {
        List<FloatMenuOption> options =
        [
            .. Styles[thing.def].Select(style => new FloatMenuOption(Name(style), () =>
            {
                thing.SetStyleDef(style);
                Refresh(thing);
            }, style.Category?.Icon, Color.white)),
            new("None".Colorize(ColoredText.SubtleGrayColor), () =>
            {
                thing.SetStyleDef(null);
                Refresh(thing);
            })
        ];
        Find.WindowStack.Add(new FloatMenu(options));
    }
}
