using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Components.Components;
using static Void.Styles;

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
        b.Div(draw: r =>
        {
            Widgets.DrawLightHighlight(r);
            Widgets.ThingIcon(r, t);
        }, style: Box().Size(Size, Size).Shrink(0f));
    }
}
