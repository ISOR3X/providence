using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

/// <summary>
///     A section for things that are not pawns (a pawn is a thing too, but has sections of its own).
/// </summary>
public abstract class ThingSection(string label) : SectionWorker<Thing>(label, SectionCategory.General)
{
    protected abstract bool Applies(Thing thing);

    public override bool ShowFor(object obj)
    {
        return obj is Thing and not Pawn && Applies((Thing)obj);
    }

    /// <summary>
    ///     Redraws a thing after its color, material or style changed, including on whoever wears or wields it.
    /// </summary>
    protected static void Refresh(Thing thing)
    {
        thing.Notify_ColorChanged();
        var wearer = thing.ParentHolder switch
        {
            Pawn_ApparelTracker a => a.pawn,
            Pawn_EquipmentTracker e => e.pawn,
            _ => null
        };
        if (wearer == null) return;
        wearer.Drawer.renderer.SetAllGraphicsDirty();
        PortraitsCache.SetDirty(wearer);
    }
}

/// <summary>The thing's icon, large, as it looks with its material, color and style (so an edit of those shows).</summary>
public class ThingSection_Preview() : ThingSection("Preview")
{
    private const float Size = 96f;

    public override int Order => 0;

    protected override bool Applies(Thing thing)
    {
        return true;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        b.Div(draw: r => Widgets.ThingIcon(r, t), style: Box().Size(Size, Size).Shrink(0f));
    }
}

public class ThingSection_StackCount() : ThingSection("Stack")
{
    public override int Order => 10;

    protected override bool Applies(Thing thing)
    {
        return thing.def.stackLimit > 1;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        b.LabeledWidget("Count", b2 => b2.InputNumber(t.stackCount, v => t.stackCount = v, 1, t.def.stackLimit));
    }
}

public class ThingSection_HitPoints() : ThingSection("Hit points")
{
    public override int Order => 20;

    protected override bool Applies(Thing thing)
    {
        return thing.def.useHitPoints;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var max = t.MaxHitPoints;
        b.LabeledSlider("Hit points", t.HitPoints, v => t.HitPoints = v, 1, max,
            formatValue: i => $"{((float)t.HitPoints / max).ToStringPercent()}");
    }
}

public class ThingSection_Quality() : ThingSection("Quality")
{
    public override int Order => 30;

    protected override bool Applies(Thing thing)
    {
        return thing.HasComp<CompQuality>();
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var comp = t.TryGetComp<CompQuality>();
        b.LabeledWidget("Quality", b2 => b2.Button(comp.Quality.GetLabel().CapitalizeFirst(),
            onClick: _ => Find.WindowStack.Add(new FloatMenu(QualityUtility.AllQualityCategories.Select(q =>
                new FloatMenuOption(q.GetLabel().CapitalizeFirst(),
                    () => comp.SetQuality(q, ArtGenerationContext.Outsider))).ToList())),
            style: Box().Width(180f)));
    }
}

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
            stuff != null ? Widgets.GetIconFor(stuff) : null, stuff?.stuffProps.color,
            onClick: _ => OpenMenu(t), style: Box().Width(180f)));
    }

    private static void OpenMenu(Thing thing)
    {
        Find.WindowStack.Add(new FloatMenu(GenStuff.AllowedStuffsFor(thing.def).Select(stuff =>
            new FloatMenuOption(CrumbInfo.Label(stuff), () =>
            {
                thing.SetStuffDirect(stuff);
                // Clothes and the like take their color from what they are made of.
                if (thing.TryGetComp<CompColorable>() != null) thing.SetColor(stuff.stuffProps.color);
                Refresh(thing);
            }, Widgets.GetIconFor(stuff), stuff.stuffProps.color)).ToList()));
    }
}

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

public class ThingSection_Tainted() : ThingSection("Tainted")
{
    public override int Order => 70;

    protected override bool Applies(Thing thing)
    {
        return thing is Apparel;
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var apparel = (Apparel)t;
        b.LabeledCheckbox("Worn by corpse", apparel.WornByCorpse, v => apparel.WornByCorpse = v,
            onHover: r => TooltipHandler.TipRegion(r, "Tainted apparel gives a mood penalty to whoever wears it."));
    }
}

/// <summary>The name and the persona traits of a bladelink weapon.</summary>
public class ThingSection_Persona() : ThingSection("Persona weapon")
{
    public override int Order => 80;

    protected override bool Applies(Thing thing)
    {
        return thing.HasComp<CompBladelinkWeapon>() || thing.HasComp<CompGeneratedNames>();
    }

    public override void DrawSectionContents(UIBranch b, Thing t, IEditorContext ctx)
    {
        var names = t.TryGetComp<CompGeneratedNames>();
        var link = t.TryGetComp<CompBladelinkWeapon>();

        b.Div(b2 =>
        {
            if (names != null)
                b2.LabeledWidget("Name", row =>
                {
                    row.Input(names.name ?? "", v => names.name = v, style: Box().Width(180f));
                    row.Button(icon: ProvidenceTex.Randomize, variant: ComponentVariant.Soft,
                        size: ComponentSize.Small, onHover: r => TooltipHandler.TipRegion(r, "Random name"),
                        onClick: _ => names.Initialize(names.Props), id: "random");
                });

            if (link == null) return;
            b2.Div(chips =>
            {
                if (link.TraitsListForReading.Count == 0)
                    chips.Text("No traits", Box().TextColor(ColoredText.SubtleGrayColor));
                foreach (var trait in link.TraitsListForReading.ToList())
                    chips.Chip(trait.LabelCap, onClose: _ => link.TraitsListForReading.Remove(trait));
            }, style: Row(GenUI.GapTiny).Padding(GenUI.GapTiny).FlexWrap());
            b2.Button("Add trait", variant: ComponentVariant.Soft, size: ComponentSize.Small,
                onClick: _ => OpenMenu(link, t), style: Box().SelfStart());
        }, style: Column(GenUI.GapSmall));
    }

    private static void OpenMenu(CompBladelinkWeapon link, Thing thing)
    {
        // The ones that fit this weapon first; the others are shown dimmed and say why when clicked.
        Find.WindowStack.Add(new FloatMenu(DefDatabase<WeaponTraitDef>.AllDefs
            .OrderBy(def => !link.CanAddTrait(def)).Select(def =>
            {
                var canAdd = link.CanAddTrait(def);
                return new FloatMenuOption(def.LabelCap.Colorize(canAdd ? Color.white : ColoredText.SubtleGrayColor),
                    () =>
                    {
                        if (canAdd) link.TraitsListForReading.Add(def);
                        else
                            Messages.Message("TraitDisallowedByKind".Translate(def.label, thing.Label),
                                MessageTypeDefOf.RejectInput);
                    });
            }).ToList()));
    }
}