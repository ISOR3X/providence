using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Lets through the defs of one mod, picked from a menu.
/// </summary>
public sealed class RowFilter_DefContentSource<TDef> : RowFilter<TDef> where TDef : Def
{
    private ModContentPack? _selected;

    public override bool Passes(TDef row)
    {
        return _selected == null || row.modContentPack == _selected;
    }

    public override void DrawFilter(UIBranch b)
    {
        b.Div(b2 =>
        {
            b2.Text("Content source", Box().Font(GameFont.Tiny));
            b2.Button(_selected?.Name ?? "Any", block: true, style: Box().MarginBottom(GenUI.GapSmall), onClick: _ =>
            {
                var options = LoadedModManager.RunningMods
                    .Where(pack => pack.AllDefs.OfType<TDef>().Any())
                    .Select(pack => new FloatMenuOption(pack.Name, () =>
                    {
                        _selected = pack;
                        MarkDirty();
                    }))
                    .Prepend(new FloatMenuOption("Any", () =>
                    {
                        _selected = null;
                        MarkDirty();
                    }))
                    .ToList();
                Find.WindowStack.Add(new FloatMenu(options));
            });    
        }, style: Column());
    }
}