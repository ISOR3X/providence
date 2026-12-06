using Verse;
using Void;
using Void.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     Lets through the rows of one mod, picked from a menu. For rows that are not defs themselves, such as a def
///     paired with something else; <see cref="RowFilter_DefContentSource{TDef}" /> is the one for defs.
/// </summary>
/// <param name="contentPack">The mod a row comes from, if any.</param>
public class RowFilter_ContentSource<T>(Func<T, ModContentPack?> contentPack) : RowFilter<T>
{
    private ModContentPack? _selected;

    // Only the mods that have a row to show, so the menu has no entries that filter everything away.
    private IReadOnlyList<ModContentPack> _packs = [];

    protected override void Initialize(IReadOnlyList<T> allRows)
    {
        _packs =
        [
            .. allRows.Select(contentPack).OfType<ModContentPack>().Distinct().OrderBy(pack => pack.Name)
        ];
    }

    public override bool Passes(T row)
    {
        return _selected == null || contentPack(row) == _selected;
    }

    protected override FilterChip? BuildChip()
    {
        return _selected == null ? null : new FilterChip($"Content source: {_selected.Name}");
    }

    public override void Reset()
    {
        if (_selected == null) return;
        _selected = null;
        MarkDirty();
    }

    public override void DrawFilter(UIBranch b)
    {
        b.Div(b2 =>
        {
            b2.Text("Content source", Box().Font(GameFont.Tiny));
            b2.Button(_selected?.Name ?? "Any", block: true, onClick: _ =>
            {
                var options = _packs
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
            }, size: ComponentSize.Small);
        }, style: Column());
    }
}

/// <summary>
///     Lets through the defs of one mod, picked from a menu.
/// </summary>
public sealed class RowFilter_DefContentSource<TDef>() : RowFilter_ContentSource<TDef>(def => def.modContentPack)
    where TDef : Def;
