using System.Reflection;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void.Components;
using static Void.Styles;

namespace Void;

public abstract class DevWindow : Window
{
    private const float TitleBarHeight = 30f;
    private readonly bool _hasSettings;
    private readonly WindowGrip _grip = new();

    protected readonly UITree _tree = new();

    private bool _maximized;
    private Rect _restoreRect;
    private bool _settingsOpen;

    /// <summary>The height the content needed, last time it was drawn. Only measured with <see cref="FitToContent" />.</summary>
    protected float contentHeight;

    protected DevWindow()
    {
        doWindowBackground = false;
        // Not Window.draggable: that drags from anywhere, including a settings sidebar's dead space. DoWindowContents
        // registers a drag area itself.
        draggable = false;
        // Not vanilla's resizer, whose widget covers the bottom right of the contents: see WindowGrip.
        resizeable = false;

        _hasSettings = Overrides(nameof(DrawSettings));
    }

    private bool Overrides(string method)
    {
        return GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .DeclaringType != typeof(DevWindow);
    }

    protected abstract string Title { get; }

    // Background, border and title bar are drawn in DoWindowContents (mirrors Window_FrameProfiler), so the window itself has no margin.
    public override float Margin => 0f;
    public override bool IsDebug => true;

    /// <summary>Whether the title bar (with its close button) is drawn. Popovers turn it off.</summary>
    protected virtual bool ShowTitleBar => true;

    /// <summary>
    ///     Whether <see cref="contentHeight" /> is measured. That lays the content out with no height limit, so anything that
    ///     fills the window (<c>Flex1</c>, <c>SizeFull</c>) shrinks to its content instead: leave it off for windows that
    ///     fill their size.
    /// </summary>
    protected virtual bool FitToContent => false;

    /// <summary>
    ///     Style of the div the window's contents are added to. Whatever it sets replaces the default (a padded column that
    ///     takes the space left under the title bar); whatever it leaves unset keeps the default. A window with a title bar
    ///     should keep <c>Flex1().MinHeight(0f)</c>, or its content runs off the bottom.
    /// </summary>
    protected virtual Style? ContentStyle => null;

    private static readonly Style DefaultContentStyle =
        Column(GenUI.GapSmall).WidthFull().Flex1().MinHeight(0f).Padding(GenUI.GapSmall);

    /// <summary>Override to give the window a settings sidebar; the title bar then shows a Settings button.</summary>
    protected virtual void DrawSettings(UIBranch b)
    {
    }

    public override void WindowOnGUI()
    {
        // Here rather than while the window is being drawn: this runs wherever the mouse is.
        if (_grip.Follow(windowRect, out var resized))
        {
            windowRect = resized;
            _maximized = false;
        }

        base.WindowOnGUI();
    }

    public sealed override void DoWindowContents(Rect inRect)
    {
        // Before the contents, so the grip takes a click on an edge from whatever is under it.
        _grip.HandleInput(windowRect);

        var isFocused = IsTopmost();
        ProfilerGui.Fill(inRect, isFocused ? ProfilerGui.FocusBorder : ProfilerGui.SurfaceBorder);
        inRect = inRect.ContractedBy(1f);
        ProfilerGui.Fill(inRect, ProfilerGui.WindowBackground);

        _tree.Build(b =>
        {
            if (ShowTitleBar) DrawTitleBar(b, isFocused);

            b.Div(DoWindowContents, style: ContentStyle?.Merge(DefaultContentStyle) ?? DefaultContentStyle);

            if (_hasSettings && _settingsOpen)
                b.Div(DrawSettings, style: Column(GenUI.GapSmall).Absolute().InsetTop(TitleBarHeight)
                    .InsetBottom(0f)
                    .InsetRight(0f)
                    .Width(260f).Padding(GenUI.GapSmall), draw: r =>
                {
                    ProfilerGui.Fill(r, isFocused ? ProfilerGui.TitleBar : ProfilerGui.TitleBarUnfocused);
                    ProfilerGui.Fill(r.LeftPartPixels(1f), ProfilerGui.Divider);
                }, blocksInput: true);
        }, Column().SizeFull());
        if (FitToContent) contentHeight = _tree.DrawMeasured(inRect);
        else _tree.Draw(inRect);

        _grip.Paint(windowRect.size);

        // After the tree, so the title bar's buttons take their clicks first (the first control to use a click wins).
        // A window without a title bar has nothing else to grab, so it drags from anywhere.
        GUI.DragWindow(ShowTitleBar
            ? new Rect(0f, 0f, windowRect.width, TitleBarHeight)
            : new Rect(0f, 0f, windowRect.width, windowRect.height));
    }

    public abstract void DoWindowContents(UIBranch b);

    /// <summary>
    ///     Similar to the Frame Profiler but this ignores FloatMenus and Tooltips
    /// </summary>
    private bool IsTopmost()
    {
        var windows = Find.WindowStack.Windows;
        for (var i = windows.Count - 1; i >= 0; i--)
        {
            if (windows[i] is ImmediateWindow or FloatMenu) continue;
            return windows[i] == this;
        }

        return false;
    }

    /// <summary>Buttons before the title, at the left of the title bar.</summary>
    protected virtual void DoTitleBarLeadingButtons(UIBranch b)
    {
    }

    /// <summary>Buttons at the right of the title bar, before the window's own.</summary>
    protected virtual void DoTitleBarButtons(UIBranch b)
    {
    }

    private void DrawTitleBar(UIBranch b, bool isFocused)
    {
        b.Div(b2 =>
            {
                DoTitleBarLeadingButtons(b2);
                // Takes the room between the buttons, so the ones after it are at the right.
                b2.Div(draw: r => ProfilerGui.Run(r.x + GenUI.GapSmall - GenUI.GapTiny, r.y, r.height, Title,
                        isFocused ? ProfilerGui.TextMain : ProfilerGui.TextDim),
                    style: Box().Flex1().MinWidth(0f).HeightFull());
                DoTitleBarButtons(b2);
                if (_hasSettings)
                    b2.Button("Settings", onClick: _ => _settingsOpen = !_settingsOpen,
                        variant: ComponentVariant.Soft, size: ComponentSize.Small);
                b2.Button(_maximized ? "▣" : "□", onClick: _ => Resize(), variant: ComponentVariant.Ghost,
                    size: ComponentSize.Small);
                b2.Button("×", onClick: _ => Close(), variant: ComponentVariant.Ghost, size: ComponentSize.Small);
            }, r =>
            {
                ProfilerGui.Fill(r, isFocused ? ProfilerGui.TitleBar : ProfilerGui.TitleBarUnfocused);
                ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider);
            },
            style: Row(GenUI.GapTiny).Height(TitleBarHeight).WidthFull().ItemsCenter()
                .Padding(GenUI.GapTiny)
                .FlexNone());
    }

    /// <summary>Toggles between filling the screen and the size/position the window had before.</summary>
    private void Resize()
    {
        if (_maximized)
        {
            windowRect = _restoreRect;
            _maximized = false;
            return;
        }

        _restoreRect = windowRect;
        windowRect = new Rect(0f, 0f, UI.screenWidth, UI.screenHeight);
        _maximized = true;
    }

    public override void PostClose()
    {
        base.PostClose();
        _tree.Dispose();
    }
}