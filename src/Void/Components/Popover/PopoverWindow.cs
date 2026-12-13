using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using static Void.Styles;

namespace Void;

/// <summary>
///     The window a popover is drawn in, with a tree of its own, so it can reach past the window of its trigger and
///     takes no room there. It follows the trigger, is as large as its content, and closes on a click elsewhere, on Esc,
///     and once its trigger is no longer drawn. A popover opened from inside it is above it and closes with it.
/// </summary>
internal sealed class PopoverWindow : Window
{
    /// <summary>
    ///     The most height there is room for is rounded down to whole steps of this, so that a trigger being scrolled does
    ///     not ask for a new style at every position: a style, once used, is kept for good.
    /// </summary>
    private const float HeightStep = 16f;

    private static readonly StyleCache<(float maxHeight, float? width)> PanelStyles = new(k =>
    {
        var style = Column(GenUI.GapTiny).P(GenUI.GapSmall).OverflowYAuto().MaxH(k.maxHeight);
        if (k.width is { } width) style.W(width);
        return style;
    });

    private readonly PopoverHandle _handle;
    private readonly Window? _owner;
    private readonly UITree _tree = new();

    /// <summary>What the tree is laid out in: the most the popover may take. The window clips it to the content.</summary>
    private Rect _area;

    public PopoverWindow(PopoverHandle handle, Window? owner)
    {
        _handle = handle;
        _owner = owner;

        // Above dialogs, also ones that absorb the input around them.
        layer = WindowLayer.Super;
        // Vanilla's closeOnClickedOutside would also close it for a click on the trigger, which then opens it again, and
        // for a click in a window it opened itself. Notify_ClickOutsideWindow decides instead.
        closeOnClickedOutside = false;
        absorbInputAroundWindow = false;
        onlyOneOfTypeAllowed = false;
        // Typing in a popover must not move the camera.
        preventCameraMotion = true;
        doWindowBackground = false;
        drawShadow = false;
        // As a float menu sounds. A popover whose trigger is no longer drawn closes silently: see WindowUpdate.
        soundAppear = SoundDefOf.FloatMenu_Open;
        soundClose = SoundDefOf.FloatMenu_Cancel;
    }

    public override float Margin => 0f;
    public override bool IsDebug => true;

    /// <summary>
    ///     A click elsewhere happened. The window closes on the next update: the window stack is going through its
    ///     windows when it says so, and cannot lose one then.
    /// </summary>
    internal bool Closing { get; private set; }

    public override void SetInitialSizeAndPosition()
    {
        // Placed from the content's size once that is known, in WindowOnGUI.
        windowRect = new Rect(_handle.Anchor.x, _handle.Anchor.yMax, 0f, 0f);
    }

    public override void WindowUpdate()
    {
        base.WindowUpdate();
        if (Closing) Close();
        // The trigger was not drawn last frame. Nobody closed it, so it makes no sound.
        else if (Time.frameCount - _handle.SeenFrame > 1) Close(false);
    }

    public override void WindowOnGUI()
    {
        // The stack goes through a copy of its windows, so one closed during this event is still asked to draw.
        if (!Find.WindowStack.IsOpen(this)) return;

        var screen = new Vector2(UI.screenWidth, UI.screenHeight);
        var room = PopoverPlacement.MaxHeight(_handle.Anchor, screen, _handle.Side);
        _area = new Rect(0f, 0f, screen.x, Mathf.Floor(room / HeightStep) * HeightStep);
        Build();

        var size = _tree.MeasureFirstChild(_area);
        if (size.x <= 0f || size.y <= 0f) return;

        windowRect = PopoverPlacement.Place(_handle.Anchor, size, screen, _handle.Side, _handle.Align);
        drawShadow = true;
        base.WindowOnGUI();
    }

    private void Build()
    {
        _tree.Build(root =>
        {
            var branch = new UIBranch(_tree, root.Key, _handle.Context);
            branch.Div(panel => _handle.Content(panel, _handle), r =>
            {
                ProfilerGui.Fill(r, ProfilerGui.SurfaceBorder);
                ProfilerGui.Fill(r.ContractedBy(1f), ProfilerGui.WindowBackground);
            },
                // The room bounds the panel, not the space it is laid out in: a root grows with its content regardless.
                style: PanelStyles.Get((_area.height, _handle.Width)), id: "panel");
        }, Column().ItemsStart());
    }

    public override void DoWindowContents(Rect inRect)
    {
        _tree.Draw(_area);
    }

    public override void Notify_ClickOutsideWindow()
    {
        var mouse = UI.MousePositionOnUIInverted;
        ClickedOutside(Find.WindowStack.GetWindowAt(mouse), mouse);
    }

    /// <summary>A click went to <paramref name="clicked" />, or to the map if that is null.</summary>
    internal void ClickedOutside(Window? clicked, Vector2 mouse)
    {
        // The trigger opens and closes the popover itself.
        if (clicked == _owner && _handle.Anchor.Contains(mouse)) return;
        // Something this popover opened, such as a popover or a float menu in it.
        if (clicked != null && IsAbove(clicked) && !IsInside(clicked)) return;

        // A click on the map only closes the popover, as with a float menu.
        if (clicked == null && Event.current.type == EventType.MouseDown) Event.current.Use();
        Closing = true;
    }

    private bool IsAbove(Window other)
    {
        var windows = Find.WindowStack.Windows;
        return windows.IndexOf(other) > windows.IndexOf(this);
    }

    /// <summary>Whether this popover's trigger is in <paramref name="other" />, directly or through other popovers.</summary>
    private bool IsInside(Window other)
    {
        for (var window = _owner; window != null; window = (window as PopoverWindow)?._owner)
            if (window == other)
                return true;

        return false;
    }

    // Enter would otherwise go on to the window below, which closes on it.
    public override void OnAcceptKeyPressed()
    {
        Event.current.Use();
    }

    public override void PostClose()
    {
        base.PostClose();
        // A text field that goes away keeps the keyboard otherwise.
        UI.UnfocusCurrentControl();
        _tree.Dispose();
        // The handle lives as long as the trigger, and would keep the window and its tree with it.
        if (_handle.Window == this) _handle.Window = null;
    }
}
