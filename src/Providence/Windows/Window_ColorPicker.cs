using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using Void;
using Void.Components;
using Void.Native;
using static Void.Components.Components;
using static Void.Styles;

namespace Providence;

/// <summary>
///     A window to pick a color: a saturation/value square with a hue strip next to it, hue/saturation/lightness
///     inputs, and a palette of ready-made colors. Like <see cref="Window_Picker{T}" /> it can preview a change as it is
///     made, and closing the window without Apply counts as cancelling.
///     <para>
///         The color is kept as hue, saturation and value rather than as an RGB color, so dragging to black or gray
///         does not lose the hue.
///     </para>
/// </summary>
/// <param name="owner">The window this one belongs to; it closes along with it.</param>
/// <param name="current">The color to start from, also shown next to the new one.</param>
/// <param name="onApply">Called with the picked color when Apply is clicked.</param>
/// <param name="palette">Ready-made colors to click; without it the palette is every <see cref="ColorDef" />.</param>
/// <param name="onPreview">Called with the color every time it changes, to show its effect before Apply.</param>
/// <param name="onRevert">Called to undo what <paramref name="onPreview" /> did, when the window closes without Apply.</param>
public class Window_ColorPicker(
    Window owner,
    Color current,
    Action<Color> onApply,
    IReadOnlyList<Color>? palette = null,
    string title = "Color",
    Action<Color>? onPreview = null,
    Action? onRevert = null) : OwnedWindow(owner)
{
    private const float SquareSize = 200f;
    private const float HueWidth = 16f;
    private const float SwatchSize = GenUI.SmallIconSize;
    private const int SquareResolution = 64;

    private readonly IReadOnlyList<Color> _palette = palette ??
    [
        .. DefDatabase<ColorDef>.AllDefsListForReading.Select(def => def.color)
    ];

    private bool _applied;
    private bool _draggingHue;
    private bool _draggingSquare;
    private float _h, _s, _v;
    private Texture2D? _hueTexture;
    private Color _lastPreviewed;
    private Texture2D? _squareTexture;
    private float _squareHue = -1f;

    public override Vector2 InitialSize => new(580f, 440f);
    protected override string Title => title;

    private Color Selected => Color.HSVToRGB(_h, _s, _v);

    public override void PreOpen()
    {
        base.PreOpen();
        Color.RGBToHSV(current, out _h, out _s, out _v);
        _lastPreviewed = current;
    }

    public override void PostClose()
    {
        base.PostClose();
        if (_hueTexture != null) UnityEngine.Object.Destroy(_hueTexture);
        if (_squareTexture != null) UnityEngine.Object.Destroy(_squareTexture);
        if (!_applied) onRevert?.Invoke();
    }

    public override void DoWindowContents(UIBranch b)
    {
        // Controls change the color while they draw, which is after this runs: so a change is noticed on the next frame.
        var selected = Selected;
        if (selected != _lastPreviewed)
        {
            _lastPreviewed = selected;
            onPreview?.Invoke(selected);
        }

        b.Div(body =>
        {
            body.Div(DrawControls, style: Column(GenUI.GapSmall).Width(SquareSize + HueWidth + GenUI.GapSmall)
                .FlexNone());
            body.Div(DrawPalette, style: Column(GenUI.GapSmall).Flex1().MinWidth(0f));
        }, style: Row(GenUI.Gap).Flex1().MinHeight(0f));

        b.Div(footer =>
        {
            footer.Button("Cancel", size: ComponentSize.Large, onClick: _ => Close());
            footer.Button("Apply", size: ComponentSize.Large, onClick: _ =>
            {
                _applied = true;
                onApply(Selected);
                Close();
            }, style: Box().Width(200f));
        }, style: Row().JustifyBetween().WidthFull().FlexNone());
    }

    private void DrawControls(UIBranch b)
    {
        b.Div(box =>
        {
            box.Div(draw: DrawSquare, style: Box().Flex1().HeightFull());
            box.Div(draw: DrawHue, style: Box().Width(HueWidth).HeightFull());
        }, style: Row(GenUI.GapSmall).Size(SquareSize + HueWidth + GenUI.GapSmall, SquareSize).FlexNone());

        var (h, s, l) = ToHsl(_h, _s, _v);
        b.LabeledWidget("Hue", b2 => b2.InputNumber(Mathf.RoundToInt(h * 360f),
            x => _h = Mathf.Min(x / 360f, 359f / 360f), 0, 360, id: "h"), labelWidth: 80f);
        b.LabeledWidget("Saturation", b2 => b2.InputNumber(Mathf.RoundToInt(s * 100f),
            x => (_s, _v) = FromHsl(h, x / 100f, l), 0, 100, id: "s"), labelWidth: 80f);
        b.LabeledWidget("Lightness", b2 => b2.InputNumber(Mathf.RoundToInt(l * 100f),
            x => (_s, _v) = FromHsl(h, s, x / 100f), 0, 100, id: "l"), labelWidth: 80f);
    }

    private void DrawPalette(UIBranch b)
    {
        b.Div(swatches =>
        {
            for (var i = 0; i < _palette.Count; i++)
            {
                var color = _palette[i];
                swatches.Div(draw: r => DrawSwatch(r, color), id: $"c{i}", style: Box().Size(SwatchSize, SwatchSize))
                    .OnClick(_ => SetFrom(color));
            }

            swatches.Div(draw: r =>
            {
                Widgets.DrawLightHighlight(r);
                Widgets.DrawHighlightIfMouseover(r);
                GUI.DrawTexture(r.ContractedBy(GenUI.GapTiny), ProvidenceTex.Randomize);
                MouseoverSounds.DoRegion(r);
            }, id: "random", style: Box().Size(SwatchSize, SwatchSize)).Tooltip(() => "Random color")
                .OnClick(_ => SetFrom(GenColor.RandomColorOpaque()));
        }, style: Row(new TaffyAxes(GenUI.GapTiny, GenUI.GapTiny)).FlexWrap().OverflowYAuto().Flex1().MinHeight(0f)
            .AlignContent(TaffyAlignContent.FlexStart));

        b.Div(strip =>
        {
            strip.Div(draw: r => DrawPreview(r, current, "Current"), style: Box().Flex1().HeightFull());
            strip.Div(draw: r => DrawPreview(r, Selected, "New"), style: Box().Flex1().HeightFull());
        }, style: Row(GenUI.GapTiny).Height(32f).WidthFull().FlexNone());
    }

    private void DrawSwatch(Rect r, Color color)
    {
        if (Selected.WithinDiffThresholdFrom(color, 0.03f)) Widgets.DrawRectFast(r, Color.white);
        else Widgets.DrawLightHighlight(r);
        Widgets.DrawHighlightIfMouseover(r);
        Widgets.DrawRectFast(r.ContractedBy(GenUI.GapTiny), color);
        MouseoverSounds.DoRegion(r);
    }

    private static void DrawPreview(Rect r, Color color, string label)
    {
        Widgets.DrawRectFast(r, color);
        // Dark or light text, whichever reads on the color.
        using (new GUIColor(color.grayscale > 0.5f ? Color.black : Color.white))
        using (new TextBlock(GameFont.Tiny, TextAnchor.MiddleCenter))
        {
            Widgets.Label(r, label);
        }
    }

    private void SetFrom(Color color)
    {
        Color.RGBToHSV(color, out var h, out _s, out _v);
        // A gray has no hue of its own, so keep the one that was there.
        if (_s > 0f && _v > 0f) _h = h;
    }

    private void DrawHue(Rect r)
    {
        _hueTexture ??= MakeHueTexture();
        GUI.DrawTexture(r, _hueTexture);

        var y = r.y + _h * r.height;
        GUI.DrawTextureWithTexCoords(new Rect(r.center.x - 6f, y - 6f, 12f, 12f), Widgets.SelectionArrow,
            new Rect(0f, 0f, 1f, 1f), true);

        if (Drag(r, ref _draggingHue, out var p))
            _h = Mathf.Min(Mathf.Clamp01((p.y - r.y) / r.height), 359f / 360f);
    }

    private void DrawSquare(Rect r)
    {
        if (_squareTexture == null || Mathf.Abs(_squareHue - _h) > 1f / 720f)
        {
            _squareTexture ??= new Texture2D(SquareResolution, SquareResolution, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            FillSquare(_squareTexture, _h);
            _squareHue = _h;
        }

        GUI.DrawTexture(r, _squareTexture);

        const float circle = 14f;
        GUI.DrawTexture(new Rect(r.x + _s * r.width - circle / 2f, r.y + (1f - _v) * r.height - circle / 2f, circle,
            circle), Widgets.ColorSelectionCircle, ScaleMode.ScaleToFit, true, 1f,
            _v > 0.5f ? Color.black : Color.white, 0f, 0f);

        if (!Drag(r, ref _draggingSquare, out var p)) return;
        _s = Mathf.Clamp01((p.x - r.x) / r.width);
        _v = Mathf.Clamp01(1f - (p.y - r.y) / r.height);
    }

    /// <summary>
    ///     Whether the mouse is dragging inside <paramref name="r" />, started by a press on it, and where.
    /// </summary>
    private static bool Drag(Rect r, ref bool dragging, out Vector2 pos)
    {
        var ev = Event.current;
        pos = ev.mousePosition;
        if (ev.button != 0) return false;
        if (ev.type == EventType.MouseDown && r.Contains(ev.mousePosition)) dragging = true;
        if (ev.type == EventType.MouseUp) dragging = false;
        if (!dragging || ev.type is not (EventType.MouseDown or EventType.MouseDrag)) return false;
        if (ev.type == EventType.MouseDrag) ev.Use();
        return true;
    }

    private static Texture2D MakeHueTexture()
    {
        var tex = new Texture2D(1, 360, TextureFormat.RGBA32, false);
        // Row 0 is the bottom, and the strip has hue 0 at the top.
        for (var y = 0; y < 360; y++) tex.SetPixel(0, y, Color.HSVToRGB((359 - y) / 360f, 1f, 1f));
        tex.Apply();
        return tex;
    }

    private static void FillSquare(Texture2D tex, float hue)
    {
        var pixels = new Color32[SquareResolution * SquareResolution];
        for (var y = 0; y < SquareResolution; y++)
        for (var x = 0; x < SquareResolution; x++)
            pixels[y * SquareResolution + x] = Color.HSVToRGB(hue, x / (SquareResolution - 1f),
                y / (SquareResolution - 1f));
        tex.SetPixels32(pixels);
        tex.Apply();
    }

    private static (float h, float s, float l) ToHsl(float h, float s, float v)
    {
        var l = v * (1f - s / 2f);
        return (h, l is 0f or 1f ? 0f : (v - l) / Mathf.Min(l, 1f - l), l);
    }

    private static (float s, float v) FromHsl(float h, float s, float l)
    {
        var v = l + s * Mathf.Min(l, 1f - l);
        return (v == 0f ? 0f : 2f * (1f - l / v), v);
    }
}
