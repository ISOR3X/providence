using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;

namespace Providence;

// The tabs of the styling section that vanilla has. Mods add theirs the same way (see IAppearanceTab).

/// <summary>The shapes of the head, drawn with the hair and beard the pawn has.</summary>
internal sealed class HeadTypeTab() : AppearanceTab<HeadTypeDef>("Head type", 10)
{
    protected override IEnumerable<HeadTypeDef> Options(Pawn pawn)
    {
        return DefDatabase<HeadTypeDef>.AllDefsListForReading.Where(d => PawnAppearance.CanUseHeadType(d, pawn));
    }

    protected override HeadTypeDef Current(Pawn pawn)
    {
        return pawn.story.headType;
    }

    protected override void Set(Pawn pawn, HeadTypeDef option)
    {
        PawnAppearance.TrySetHeadType(option, pawn);
    }

    protected override void DrawTile(Rect tile, Pawn pawn, HeadTypeDef option)
    {
        using var view = TileView.Begin(tile.ContractedBy(2f), 1.3f, 0.05f);
        PawnTiles.Head(view, pawn, option, pawn.story.hairDef, pawn.style.beardDef);
    }
}

internal sealed class BodyTypeTab() : AppearanceTab<BodyTypeDef>("Body type", 20)
{
    public override TabPreview Preview => TabPreview.Body;

    protected override IEnumerable<BodyTypeDef> Options(Pawn pawn)
    {
        return DefDatabase<BodyTypeDef>.AllDefsListForReading.Where(d => PawnAppearance.CanUseBodyType(d, pawn));
    }

    protected override BodyTypeDef Current(Pawn pawn)
    {
        return pawn.story.bodyType;
    }

    protected override void Set(Pawn pawn, BodyTypeDef option)
    {
        PawnAppearance.TrySetBodyType(option, pawn);
    }

    protected override void DrawTile(Rect tile, Pawn pawn, BodyTypeDef option)
    {
        using var view = TileView.Begin(tile.ContractedBy(2f), 1.1f, -0.1f);
        PawnTiles.Body(view, pawn, option);
    }
}

internal sealed class HairTab() : AppearanceTab<HairDef>("Hair", 30)
{
    public override bool On(Pawn pawn)
    {
        return pawn.style != null && !pawn.DevelopmentalStage.Baby() && !pawn.DevelopmentalStage.Newborn();
    }

    protected override IEnumerable<HairDef> Options(Pawn pawn)
    {
        return DefDatabase<HairDef>.AllDefsListForReading;
    }

    protected override HairDef Current(Pawn pawn)
    {
        return pawn.story.hairDef;
    }

    protected override void Set(Pawn pawn, HairDef option)
    {
        PawnAppearance.TrySetHairFor(option, pawn);
    }

    protected override void DrawTile(Rect tile, Pawn pawn, HairDef option)
    {
        using var view = TileView.Begin(tile.ContractedBy(2f), 1.3f, 0.05f);
        PawnTiles.Head(view, pawn, pawn.story.headType, option, pawn.style.beardDef);
    }
}

internal sealed class BeardTab() : AppearanceTab<BeardDef>("Beard", 40)
{
    public override bool On(Pawn pawn)
    {
        return pawn.style is { CanWantBeard: true };
    }

    protected override IEnumerable<BeardDef> Options(Pawn pawn)
    {
        return DefDatabase<BeardDef>.AllDefsListForReading;
    }

    protected override BeardDef Current(Pawn pawn)
    {
        return pawn.style.beardDef;
    }

    protected override void Set(Pawn pawn, BeardDef option)
    {
        PawnAppearance.TrySetBeardFor(option, pawn);
    }

    protected override void DrawTile(Rect tile, Pawn pawn, BeardDef option)
    {
        using var view = TileView.Begin(tile.ContractedBy(2f), 1.7f, -0.2f);
        PawnTiles.Head(view, pawn, pawn.story.headType, pawn.story.hairDef, option);
    }
}

/// <summary>The tattoos are Ideology's. The game draws them in the pawn's skin color, so there is no ink to pick.</summary>
internal abstract class TattooTab(string label, int order, TattooType type) : AppearanceTab<TattooDef>(label, order)
{
    public override bool On(Pawn pawn)
    {
        return ModsConfig.IdeologyActive && pawn.style != null;
    }

    protected override IEnumerable<TattooDef> Options(Pawn pawn)
    {
        return DefDatabase<TattooDef>.AllDefsListForReading.Where(t => t.tattooType == type);
    }

    protected override TattooDef? Current(Pawn pawn)
    {
        return type == TattooType.Face ? pawn.style.FaceTattoo : pawn.style.BodyTattoo;
    }

    protected override void Set(Pawn pawn, TattooDef option)
    {
        PawnAppearance.TrySetTattooFor(option, pawn);
    }
}

internal sealed class FaceTattooTab() : TattooTab("Face tattoo", 50, TattooType.Face)
{
    protected override void DrawTile(Rect tile, Pawn pawn, TattooDef option)
    {
        // Without hair and beard, which would cover it.
        using var view = TileView.Begin(tile.ContractedBy(2f), 1.5f, 0f);
        PawnTiles.Head(view, pawn, pawn.story.headType, faceTattoo: option);
    }
}

internal sealed class BodyTattooTab() : TattooTab("Body tattoo", 60, TattooType.Body)
{
    public override TabPreview Preview => TabPreview.Body;

    protected override void DrawTile(Rect tile, Pawn pawn, TattooDef option)
    {
        using var view = TileView.Begin(tile.ContractedBy(2f), 1.1f, -0.1f);
        PawnTiles.Body(view, pawn, pawn.story.bodyType, option);
    }
}
