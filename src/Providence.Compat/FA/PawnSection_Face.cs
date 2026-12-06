using FacialAnimation;
using Providence.Components;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence.Compat.FA;

/// <summary>
///     The face Facial Animation draws on a pawn: a preview of the head on the left, and on the right a tab for each part
///     over a grid of the types that part can have. A click on a tile gives the pawn that type. Goes at the bottom of the
///     pawn's appearance tab, under a heading of its own.
/// </summary>
[RequiresMod("Nals.FacialAnimation")]
public class PawnSection_Face() : SlottedSectionWorker<Pawn>("Face")
{
    private const float TileSize = 92f;

    // Zoomed in on the head.
    private const float PreviewZoom = 2.4f;
    private static readonly Vector3 PreviewOffset = new(0f, 0f, 0.35f);

    private readonly Dictionary<(FaceTypeDef, Gender), Texture2D?> _textures = [];

    private FacePart _tab = FaceParts.Head;

    protected override Slot AttachTo => TabWorker.Of<PawnTab_Appearance>().Bottom;

    public override int Order => 100;

    public override bool ShowFor(object obj)
    {
        return obj is Pawn { story: not null } pawn && FaceParts.All.Any(part => part.On(pawn));
    }

    protected override void DrawSectionContents(UIBranch b, Pawn pawn, IEditorContext ctx)
    {
        b.Heading(Label);

        if (UnavailableReason(pawn) is { } reason)
        {
            b.Text(reason, Box().TextColor(ColoredText.SubtleGrayColor));
            return;
        }

        var parts = FaceParts.All.Where(part => part.On(pawn)).ToList();
        foreach (var part in parts) part.Initialize(pawn);

        // The selected tab is kept from pawn to pawn, but not every race has every part.
        var tab = parts.Contains(_tab) ? _tab : parts[0];

        b.Div(b2 =>
        {
            b2.PawnPortrait(pawn, Rot4.South, PreviewOffset, PreviewZoom, false).Width(212f).HeightFull();
            b2.Div(b3 =>
            {
                b3.Tabs(parts, tab, part => part.Label, part => _tab = part);
                DrawGrid(b3, pawn, tab);
            }, style: Column(GenUI.GapTiny).MinWidth(0f).Flex1());
        }).Row().Gap(4f);

        if (pawn.GetComp<EyeballControllerComp>() is { } eyes)
            b.LabeledColorPicker("Eye color", EyeColors.Left(eyes), onClick: _ => EyeColors.OpenMenu(pawn, eyes, ctx),
                secondColor: EyeColors.Right(eyes));
    }

    /// <summary>Why the mod draws no face on this pawn, if it does not: its settings turn it off by gender, race and xenotype.</summary>
    private static string? UnavailableReason(Pawn pawn)
    {
        var settings = FacialAnimationMod.Settings;
        var genderEnabled = pawn.gender switch
        {
            Gender.Female => settings.EnableFemaleDrawing,
            Gender.Male => settings.EnableMaleDrawing,
            _ => settings.EnableNeitherDrawing
        };
        if (!genderEnabled) return "Facial Animation is turned off for this gender in its mod settings.";
        if (!settings.ShouldDrawRaceXenoType(pawn))
            return "Facial Animation is turned off for this race or xenotype in its mod settings.";
        return null;
    }

    private void DrawGrid(UIBranch b, Pawn pawn, FacePart part)
    {
        var current = part.Current(pawn);

        b.Div(b2 =>
            {
                foreach (var type in part.Options(pawn))
                    b2.Div(draw: r => DrawTile(r, pawn, part, type, type == current),
                            style: Box().Width(TileSize).Height(TileSize).FlexNone(), id: type.defName)
                        .OnClick(_ => part.Set(pawn, type))
                        .Tooltip(() => TooltipOf(type));
            }, style: Row().FlexWrap().Gap(4f).Height((TileSize + 4f) * 2 - 4f)
                .OverflowYAuto().JustifyStart().ItemsStart().AlignContent(TaffyAlignContent.FlexStart),
            id: "grid:" + part.Label);
    }

    /// <summary>The pawn's face with this type in place of its own, so a part is seen where it goes.</summary>
    private void DrawTile(Rect r, Pawn pawn, FacePart part, FaceTypeDef type, bool selected)
    {
        Widgets.DrawLightHighlight(r);
        if (selected) Widgets.DrawHighlightSelected(r);
        Widgets.DrawHighlightIfMouseover(r);
        MouseoverSounds.DoRegion(r);

        // Texture coordinates run from the bottom up.
        var crop = part.Crop;
        var coords = new Rect(crop.x, 1f - crop.yMax, crop.width, crop.height);

        foreach (var layer in FaceParts.Layers)
        {
            var shown = layer == part ? type : layer.Current(pawn);
            if (shown == null || TextureOf(shown, pawn.gender) is not { } texture) continue;
            var area = r.ContractedBy(4f);
            if (layer == FaceParts.Eyes && pawn.GetComp<EyeballControllerComp>() is { } eyes)
            {
                // Each eye has its own color, and the crops are centered, so each is in its own half.
                var half = new Vector2(coords.width / 2f, coords.height);
                DrawTinted(area.LeftHalf(), texture, new Rect(coords.position, half), EyeColors.Left(eyes));
                DrawTinted(area.RightHalf(), texture, new Rect(new Vector2(coords.center.x, coords.y), half),
                    EyeColors.Right(eyes));
            }
            else
            {
                DrawTinted(area, texture, coords, layer.ColorOn(pawn));
            }
        }
    }

    private static void DrawTinted(Rect r, Texture2D texture, Rect coords, Color color)
    {
        using (new GUIColor(color))
        {
            GUI.DrawTextureWithTexCoords(r, texture, coords);
        }
    }

    /// <summary>The type seen from the front, at rest; null if it has no such texture.</summary>
    private Texture2D? TextureOf(FaceTypeDef type, Gender gender)
    {
        if (_textures.TryGetValue((type, gender), out var texture)) return texture;

        var path = string.Format(GraphicHelper.GetTexPathPrefix(type, gender), "normal") + "_south";
        return _textures[(type, gender)] = ContentFinder<Texture2D>.Get(path, false);
    }

    private static string TooltipOf(FaceTypeDef type)
    {
        var desc = type.label.NullOrEmpty() ? type.ReadableDefName() : type.LabelCap.ToString();
        if (type.modContentPack is { } mod)
            desc += $"\n\n{mod.Name}".Colorize(ColoredText.SubtleGrayColor);
        return desc;
    }
}