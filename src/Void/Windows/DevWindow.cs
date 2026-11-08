using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void.Components;
using static Void.Styles;

namespace Void;

public abstract class DevWindow : Window
{
    protected readonly UITree _tree = new();

    private bool _maximized;
    private Rect _restoreRect;

    /// <summary>The height the content needed, last time it was drawn. Only measured with <see cref="FitToContent" />.</summary>
    protected float contentHeight;

    protected DevWindow()
    {
        doWindowBackground = false;
        draggable = true;
        resizeable = true;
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

    private static Style DefaultContentStyle =>
        Column(GenUI.GapSmall).WidthFull().Flex1().MinHeight(0f).Padding(GenUI.GapSmall);

    public sealed override void DoWindowContents(Rect inRect)
    {
        var isFocused = IsTopmost();
        ProfilerGui.Fill(inRect, isFocused ? ProfilerGui.FocusBorder : ProfilerGui.SurfaceBorder);
        inRect = inRect.ContractedBy(1f);
        ProfilerGui.Fill(inRect, ProfilerGui.WindowBackground);

        _tree.Build(b =>
        {
            if (ShowTitleBar) DrawTitleBar(b, isFocused);
            // The window's own style wins; the default fills in whatever it leaves unset.
            b.Div(DoWindowContents, style: ContentStyle?.Merge(DefaultContentStyle) ?? DefaultContentStyle);
        }, Column().SizeFull());
        if (FitToContent) contentHeight = _tree.DrawMeasured(inRect);
        else _tree.Draw(inRect);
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

    protected virtual void DoTitleBarButtons(UIBranch b)
    {
    }

    private void DrawTitleBar(UIBranch b, bool isFocused)
    {
        b.Div(b2 =>
            {
                DoTitleBarButtons(b2);
                b2.Button(_maximized ? "▣" : "□", onClick: _ => Resize(), variant: ComponentVariant.Ghost,
                    size: ComponentSize.Small);
                b2.Button("×", onClick: _ => Close(), variant: ComponentVariant.Ghost, size: ComponentSize.Small);
            }, r =>
            {
                ProfilerGui.Fill(r, isFocused ? ProfilerGui.TitleBar : ProfilerGui.TitleBarUnfocused);
                ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider);
                ProfilerGui.Run(r.x + GenUI.GapSmall, r.y, r.height, Title,
                    isFocused ? ProfilerGui.TextMain : ProfilerGui.TextDim);
            },
            style: Row(GenUI.GapTiny).Height(30f).WidthFull().JustifyEnd().ItemsCenter().Padding(GenUI.GapTiny)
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