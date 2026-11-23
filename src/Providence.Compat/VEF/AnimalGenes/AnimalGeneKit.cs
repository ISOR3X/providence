using UnityEngine;
using VEF.AnimalGenes;
using Verse;
using Void;

namespace Providence.Compat.VEF.AnimalGenes;

/// <summary>What the animal gene section and its picker have in common.</summary>
internal static class AnimalGeneKit
{
    // Built on first use: the defs are not loaded yet when this class is first touched at startup.
    private static Dictionary<AnimalGeneFamilyTagDef, List<AnimalGeneDef>>? _ladders;

    private static Dictionary<AnimalGeneFamilyTagDef, List<AnimalGeneDef>> Ladders => _ladders ??=
        DefDatabase<AnimalGeneDef>.AllDefsListForReading
            .Where(g => g.familyTag != null)
            .GroupBy(g => g.familyTag)
            .ToDictionary(f => f.Key, f => f.OrderBy(g => g.GeneLevel).ToList());

    /// <summary>Every family that has a gene, in the order the game's own gene tab puts them.</summary>
    public static IEnumerable<AnimalGeneFamilyTagDef> Families =>
        Ladders.Keys.OrderBy(f => f.order).ThenBy(f => f.label);

    /// <summary>
    ///     The genes of a family from the worst rank to the best. A family is a ladder: an animal has one of its genes,
    ///     and moving it up or down swaps that for the one of the next rank. Some families are a single gene.
    /// </summary>
    public static IReadOnlyList<AnimalGeneDef> Ladder(AnimalGeneFamilyTagDef family)
    {
        return Ladders.TryGetValue(family, out var ladder) ? ladder : [];
    }

    public static AnimalGeneDef? AtLevel(AnimalGeneFamilyTagDef family, int level)
    {
        return Ladder(family).FirstOrDefault(g => g.GeneLevel == level);
    }

    /// <summary>The animal's gene of the family, if it has one.</summary>
    public static AnimalGeneDef? Owned(CompAnimalGenes comp, AnimalGeneFamilyTagDef family)
    {
        return comp.genes.FirstOrDefault(g => g.familyTag == family);
    }

    /// <summary>
    ///     The rank to start on when giving a gene of the family: the one the animal has, else the average gene
    ///     (stability 0), else the middle of the ladder.
    /// </summary>
    public static int StartLevel(CompAnimalGenes comp, AnimalGeneFamilyTagDef family)
    {
        var ladder = Ladder(family);
        var gene = Owned(comp, family) ?? ladder.FirstOrDefault(g => g.stability == 0) ??
            (ladder.Count > 0 ? ladder[ladder.Count / 2] : null);
        return gene?.GeneLevel ?? 0;
    }

    /// <summary>
    ///     The gene's icon on the game's own background for its rank (red for the worst up to green for the best), as
    ///     on its gene tab, so the rank shows at a glance.
    /// </summary>
    public static void DrawIcon(Rect r, AnimalGeneDef? gene)
    {
        if (gene == null) return;
        GUI.DrawTexture(r, ITab_AnimalGenes.GetBackGround(gene.stability).Texture);
        using (new GUIColor(gene.IconColor))
        {
            Widgets.DrawTextureFitted(r, gene.Icon, 0.9f);
        }
    }
}
