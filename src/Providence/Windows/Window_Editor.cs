using LudeonTK;
using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.ProfilerUI;
using Void;
using Void.Components;
using static Void.Styles;

internal class Window_Editor : DevWindow, IEditorContext
{
    /// <summary>Static, so what is folded open survives closing and reopening the editor (and keys on objects weakly).</summary>
    private static readonly ObjectExplorer _explorer = new();

    /// <summary>Static for the same reason: the sidebar stays hidden when the editor is opened again.</summary>
    private static bool _sidebarOpen = true;

    /// <summary>The open tab's category. Static for the same reason; falls back to the first tab if there is no such one.</summary>
    private static string? _tabId;

    /// <summary>What is open and where it has been, in the game being played.</summary>
    private static EditorState State => EditorState.Current;

    public Window_Editor()
    {
        closeOnClickedOutside = true;
        // A section that failed is tried again by a new editor window.
        SectionGuard.Reset();
        // Without a game (main menu) there is nothing real to edit, so show the mock to try out widgets on.
        if (Current.Game == null) Navigate(MockObject.Instance);
        else if (!State.Target.TryGetTarget(out _)) Navigate(Current.Game);
    }

    public Window_Editor(object target) : this()
    {
        Navigate(target);
    }

    protected override void DoTitleBarLeadingButtons(UIBranch b)
    {
        b.PanelToggle(PanelSide.Left, _sidebarOpen, open => _sidebarOpen = open)
            .Tooltip(() => _sidebarOpen ? "Hide the explorer" : "Show the explorer");
    }

    protected override void DoTitleBarButtons(UIBranch b)
    {
        if (!State.Target.TryGetTarget(out var target)) return;

        if (target is not Pawn pawn) return;

        b.Button("Save", size: ComponentSize.Small, onClick: _ => Find.WindowStack.Add(new Window_SavePawn(pawn, this)));
        b.Button("Load", size: ComponentSize.Small, onClick: _ => Window_LoadPawn.Open(this, Navigate));
    }

    private static readonly Style NoPadding = Box().Padding(0f);

    protected override Style? ContentStyle => NoPadding;
    
    public override Vector2 InitialSize => Page.StandardSize;

    protected override string Title => "Editor";

    /// <summary>
    ///     So we can pass the window instance easily to sections and such.
    /// </summary>
    public Window Window => this;

    public void Navigate(object to)
    {
        State.Target.SetTarget(to);
        State.History.Push(to);
    }

    [DebugAction("Providence", "Open editor", allowedGameStates = AllowedGameStates.Invalid)]
    public static void Open()
    {
        if (Find.WindowStack.IsOpen<Window_Editor>()) Find.WindowStack.TryRemove(typeof(Window_Editor));
        else Find.WindowStack.Add(new Window_Editor());
    }

    public override void DoWindowContents(UIBranch b)
    {
        if (!State.Target.TryGetTarget(out var target)) return;

        // Removed or destroyed while open (by a section, say): move to what it was in, else there is nothing to show.
        if (!CrumbInfo.IsValid(target))
        {
            var near = CrumbInfo.NearestValid(target);
            if (near == null) return;
            Navigate(near);
            target = near;
        }

        // Each category with something to show is a tab. The one that was open stays so across objects that have it too.
        var categories = SectionWorker.ForCategorised(target).ToList();
        var current = categories.FirstOrDefault(g => g.Key.Id == _tabId) ?? categories.FirstOrDefault();

        b.Div(b2 =>
        {
            if (_sidebarOpen) DrawSidebar(b2, target);
            b2.Div(b3 =>
            {
                DrawHeader(b3, target);
                DrawBreadCrumbs(b3, target);

                b3.Div(b4 =>
                {
                    b4.Button("◀", onClick: _ =>
                        {
                            var p = State.History.Back();
                            if (p != null) State.Target.SetTarget(p);
                        }, disabled: !State.History.CanGoBack, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                        style: Box().Height(30f));
                    b4.Button("▶", onClick: _ =>
                        {
                            var p = State.History.Forward();
                            if (p != null) State.Target.SetTarget(p);
                        }, disabled: !State.History.CanGoForward, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                        style: Box().Height(30f));

                    b4.Div(draw: r => { ProfilerGui.Fill(r, ProfilerGui.Divider); }, style: Box().Width(1f));

                    DrawTabs(b4, categories, current);
                }, style: Row(), draw: r =>
                {
                    ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider);
                    ProfilerGui.Fill(r.TopPartPixels(1f), ProfilerGui.Divider);
                });

                DrawContent(b3, target, current);
            }, style: Column().HeightFull().Flex1());
        }, style: Row().HeightFull());
    }

    private static void DrawTabs(UIBranch b, List<IGrouping<SectionCategory, SectionWorker>> categories,
        IGrouping<SectionCategory, SectionWorker>? current)
    {
        b.Tabs([.. categories.Select(g => g.Key)], current?.Key, c => c.Label, c => _tabId = c.Id,
            style: Box().PadBottom(1f))
            .Paint(r => ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider));
    }

    /// <summary>The open tab, drawn by the object's <see cref="ObjectLayout" />.</summary>
    private void DrawContent(UIBranch b, object t, IGrouping<SectionCategory, SectionWorker>? tab)
    {
        if (tab == null) return;

        var scope = new LayoutScope(t, this, tab.Key, [.. tab]);
        // A fresh id per tab, so one tab's nodes and state never leak into another's.
        b.Div(b2 => ObjectLayout.For(t).DrawCategory(b2, scope),
            style: Column(GenUI.GapTiny).OverflowYAuto().Flex1().MinHeight(0f).Padding(GenUI.GapSmall),
            id: "tab:" + tab.Key.Id);
    }

    private void DrawSidebar(UIBranch b, object t)
    {
        _explorer.Draw(b, (object?)Current.Game ?? MockObject.Instance, t, Navigate);
    }

    private void DrawHeader(UIBranch b, object t)
    {
        var (icon, color) = CrumbInfo.Icon(t);

        b.Div(b2 =>
            {
                if (t is Thing thing)
                    b2.Div(draw: r => Widgets.ThingIcon(r, thing),
                        style: Box().Size(GenUI.SmallIconSize, GenUI.SmallIconSize).SelfCenter().Shrink(0f));
                else
                    b2.Icon(icon ?? Widgets.PlaceholderIconTex, color, ComponentSize.Large);
                b2.Text(CrumbInfo.Label(t), Box().Font(GameFont.Medium));
            },
            style: Row(GenUI.GapTiny).Padding(GenUI.GapSmall).PadBottom(GenUI.GapTiny));
    }

    private void DrawBreadCrumbs(UIBranch b, object t)
    {
        b.Div(b2 =>
        {
            var chain = CrumbInfo.Ancestry(t).Reverse().Append(t);
            foreach (var (idx, e) in chain.Index())
            {
                var siblings = CrumbInfo.Siblings(e) ?? [e];
                if (idx > 0)
                    b2.Button("›", onClick: _ =>
                        {
                            // This feels funky, needs a better solution at some point.
                            List<FloatMenuOption> opts = [];
                            foreach (var s in siblings)
                            {
                                var label = CrumbInfo.Label(s);
                                var (icon, color) = CrumbInfo.Icon(s, 24f);
                                opts.Add(s is Thing thing
                                    ? new FloatMenuOption(label, () => Navigate(s), thing, Color.white)
                                    : new FloatMenuOption(label, () => Navigate(s),
                                        icon as Texture2D ?? Widgets.PlaceholderIconTex, color));
                            }

                            Find.WindowStack.Add(new FloatMenu(opts));
                        }, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                        style: Box().TextColor(ColoredText.SubtleGrayColor));

                b2.Button(CrumbInfo.Label(e), onClick: _ =>
                    {
                        if (e != t) Navigate(e);
                    }, variant: ComponentVariant.Ghost, size: ComponentSize.Small,
                    style: Box().TextColor(ColoredText.SubtleGrayColor).PadX(GenUI.GapTiny));
            }
        }, style: Box().Gap(GenUI.GapTiny).Margin(GenUI.GapSmall).MarginTop(0f));
    }
}