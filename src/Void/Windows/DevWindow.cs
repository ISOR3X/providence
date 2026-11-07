using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void;
using Void.Components;
using Void.Native;
using static Void.Styles;

namespace Void;

public abstract class DevWindow : Window
{
    protected abstract string Title { get; }

    // Background, border and title bar are drawn in DoWindowContents (mirrors Window_FrameProfiler), so the window itself has no margin.
    public override float Margin => 0f;
    public override bool IsDebug => true;

    protected readonly UITree _tree = new();

    protected DevWindow()
    {
        doWindowBackground = false;
        draggable = true;
        resizeable = true;
    }

    public sealed override void DoWindowContents(Rect inRect)
    {
        var isFocused = IsTopmost();
        ProfilerGui.Fill(inRect, isFocused ? ProfilerGui.FocusBorder : ProfilerGui.SurfaceBorder);
        inRect = inRect.ContractedBy(1f);
        ProfilerGui.Fill(inRect, ProfilerGui.WindowBackground);

        _tree.Build(b =>
        {
            DrawTitleBar(b, isFocused);
            b.Div(b2 =>
            {
                DoWindowContents(b2);
                // Takes what the title bar leaves. SizeFull would make it as tall as the whole window, on top of the title
                // bar, so everything inside would run off the bottom.
            }, style: Column(GenUI.GapSmall).WidthFull().Flex1().MinHeight(0f).Padding(GenUI.GapSmall));
        }, style: Column().SizeFull());
        _tree.Draw(inRect);
    }

    abstract public void DoWindowContents(UIBranch b);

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

    protected virtual void DoTitleBarButtons(UIBranch b) { }

    private void DrawTitleBar(UIBranch b, bool isFocused)
    {
        b.Div(b2 =>
        {
            DoTitleBarButtons(b2);
            b2.Button("×", onClick: _ => Close(), variant: ComponentVariant.Ghost, size: ComponentSize.Small);
        }, draw: r =>
        {
            ProfilerGui.Fill(r, isFocused ? ProfilerGui.TitleBar : ProfilerGui.TitleBarUnfocused);
            ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider);
            ProfilerGui.Run(r.x + GenUI.GapSmall, r.y, r.height, Title, isFocused ? ProfilerGui.TextMain : ProfilerGui.TextDim);
        }, style: Row(GenUI.GapTiny).Height(30f).WidthFull().JustifyEnd().ItemsCenter().Padding(GenUI.GapTiny).FlexNone());
    }

    public override void PostClose()
    {
        base.PostClose();

        _tree.Dispose();
    }
}
