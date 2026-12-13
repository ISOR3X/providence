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
    /// <summary>As large as the area, so the panel shrinks to the room there is and scrolls.</summary>
    private static readonly Style RootStyle = Column().ItemsStart().SizeFull().Freeze();

    /// <summary>The panel by its width and least width; 0 is none, for one as wide as its content.</summary>
    private static readonly StyleCache<(float width, float minWidth)> PanelStyles = new(k =>
    {
        var style = Column(GenUI.GapTiny).P(8f).OverflowYAuto();
        if (k.width > 0f) style.W(k.width);
        if (k.minWidth > 0f) style.MinW(k.minWidth);
        return style;
    });

    private readonly PopoverHandle _handle;
    private readonly UITree _tree = new();

    /// <summary>What the tree is laid out in: the most the popover may take. The window clips it to the content.</summary>
    private Rect _area;

    /// <summary>The key of the panel's node, for the state its content keeps there.</summary>
    private ulong _panel;

    /// <summary>The side it is on. Kept while it fits, so that content that gets shorter does not make it jump.</summary>
    private PopoverSide _side;

    public PopoverWindow(PopoverHandle handle, Window? owner)
    {
        _handle = handle;
        Owner = owner;
        _side = handle.Side;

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

    /// <summary>The window the trigger is in: another popover's, if this one was opened from inside one.</summary>
    internal Window? Owner { get; }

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
        _area = new Rect(0f, 0f, screen.x, PopoverPlacement.MaxHeight(_handle.Anchor, screen, _side));
        Build();

        var size = _tree.MeasureFirstChild(_area);
        if (size.x <= 0f || size.y <= 0f) return;

        windowRect = PopoverPlacement.Place(_handle.Anchor, size, screen, ref _side, _handle.Align);
        drawShadow = true;
        base.WindowOnGUI();
    }

    private void Build()
    {
        var (width, minWidth) = (_handle.Width ?? 0f, 0f);
        if (_handle.AtLeastTriggerWidth)
        {
            var trigger = Mathf.Round(_handle.Anchor.width);
            if (width > 0f) width = Mathf.Max(width, trigger);
            else minWidth = trigger;
        }

        _tree.Build(
            root => _panel = root.Div(panel => _handle.Content(panel, _handle),
                r => ProfilerGui.Bordered(r, ProfilerGui.WindowBackground, ProfilerGui.SurfaceBorder),
                style: PanelStyles.Get((width, minWidth)), id: "panel").Key,
            RootStyle, _handle.Context);
    }

    /// <summary>How many nodes the content built, for tests.</summary>
    internal int NodeCount => _tree.NodeCount;

    /// <summary>State the content keeps on the panel, for tests.</summary>
    internal T? State<T>(string key) where T : class
    {
        return _tree.Nodes.Get<T>(_panel, key);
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
        if (clicked == Owner && _handle.Anchor.Contains(mouse)) return;
        // A popover opened from inside this one, which can be under it once this one has been clicked.
        if (clicked is PopoverWindow popover && popover.IsInside(this)) return;
        // Something else this popover opened, such as a float menu in it.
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
        for (var window = Owner; window != null; window = (window as PopoverWindow)?.Owner)
            if (window == other)
                return true;

        return false;
    }

    // Here rather than in the content, which only gets keys while its window has the keyboard: a popover that closes
    // does not hand that back to the one it was opened from.
    public override void ExtraOnGUI()
    {
        var e = Event.current;
        // Enter comes through OnAcceptKeyPressed.
        if (e.type != EventType.KeyDown || e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) return;
        if (Closing || _handle.KeyPressed is not { } pressed) return;
        if (Find.WindowStack.Windows.Any(w => w is PopoverWindow { Closing: false } inner && inner.Owner == this))
            return;
        if (pressed(e.keyCode)) e.Use();
    }

    // The window stack takes Enter before the content can. Used up either way, as it would otherwise go on to the
    // window below, which closes on it.
    public override void OnAcceptKeyPressed()
    {
        Event.current.Use();
        _handle.KeyPressed?.Invoke(KeyCode.Return);
    }

    public override void PostClose()
    {
        base.PostClose();
        // A text field that goes away keeps the keyboard otherwise.
        UI.UnfocusCurrentControl();
        _tree.Dispose();
        // The handle lives as long as the trigger, and would keep the window and its tree with it, and what the
        // content's key handler holds on to.
        if (_handle.Window != this) return;
        _handle.Window = null;
        _handle.KeyPressed = null;
    }
}
