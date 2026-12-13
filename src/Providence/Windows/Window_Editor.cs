using LudeonTK;
using Providence;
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

    /// <summary>The open tab's id. Static for the same reason; falls back to the first tab if there is no such one.</summary>
    private static string? _tabId;

    private static readonly Style NoPadding = Box().P(0f);

    public Window_Editor()
    {
        closeOnClickedOutside = true;
        // Without a game (main menu) there is nothing real to edit, so show the mock to try out widgets on.
        if (Current.Game == null) Navigate(MockObject.Instance);
        else if (!State.Target.TryGetTarget(out _)) Navigate(Current.Game);
    }

    public Window_Editor(object target) : this()
    {
        Navigate(target);
    }

    /// <summary>What is open and where it has been, in the game being played.</summary>
    private static EditorState State => EditorState.Current;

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

    protected override void DoTitleBarLeadingButtons(UIBranch b)
    {
        State.Target.TryGetTarget(out var target);
        b.DropdownMenu((t, menu) => t.HamburgerButton(menu.Toggle).Tooltip(() => "Menu"), MenuItems(target),
            style: Box().SelfCenter());

        b.PanelToggle(PanelSide.Left, _sidebarOpen, open => _sidebarOpen = open)
            .Tooltip(() => _sidebarOpen ? "Hide the explorer" : "Show the explorer");
    }

    /// <summary>
    ///     The menu in the title bar: Save and Load, each with what <paramref name="target" /> can do. A pawn can be
    ///     saved and loaded; with nothing else to offer, an item that cannot be picked says so.
    /// </summary>
    private List<MenuItem> MenuItems(object? target)
    {
        var pawn = target as Pawn;

        return
        [
            new MenuItem("Save")
            {
                Children =
                [
                    pawn != null
                        ? new MenuItem(pawn.LabelShortCap,
                            () => Find.WindowStack.Add(new Window_SavePawn(pawn, this)))
                        {
                            // The head of a person, as the tables show it.
                            Icon = PortraitsCache.Get(pawn, new Vector2(48f, 48f), Rot4.South,
                                pawn.RaceProps.Humanlike ? new Vector3(0f, 0f, 0.35f) : default,
                                pawn.RaceProps.Humanlike ? 2f : 1f, renderHeadgear: false)
                        }
                        : new MenuItem("No options available")
                ]
            },
            new MenuItem("Load")
            {
                // Loading does not use the pawn, it only goes where pawns are what is being edited.
                Children = [new MenuItem("Pawn...", () => Window_LoadPawn.Open(this, Navigate))]
            }
        ];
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

        // Each tab with something to show is shown. The one that was open stays so across objects that have it too.
        var tabs = TabWorker.For(target);
        var current = tabs.FirstOrDefault(t => t.Id == _tabId) ?? tabs.FirstOrDefault();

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
                        }, disabled: !State.History.CanGoBack, variant: ComponentVariant.Ghost,
                        size: ComponentSize.Small,
                        style: Box().H(30f));
                    b4.Button("▶", onClick: _ =>
                        {
                            var p = State.History.Forward();
                            if (p != null) State.Target.SetTarget(p);
                        }, disabled: !State.History.CanGoForward, variant: ComponentVariant.Ghost,
                        size: ComponentSize.Small,
                        style: Box().H(30f));

                    b4.Div(draw: r => { ProfilerGui.Fill(r, ProfilerGui.Divider); }, style: Box().W(1f));

                    DrawTabs(b4, tabs, current);
                }, style: Row(), draw: r =>
                {
                    ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider);
                    ProfilerGui.Fill(r.TopPartPixels(1f), ProfilerGui.Divider);
                });

                DrawContent(b3, target, current);
                // MinW(0): a flex item is no narrower than its content unless told it may be, and the content here can be wider
                // than the window (a row of tabs that scrolls), which would take the whole editor out of it.
            }, style: Column().HFull().Flex1().MinW(0f));
        }, style: Row().HFull());
    }

    private static void DrawTabs(UIBranch b, List<TabWorker> tabs, TabWorker? current)
    {
        b.Tabs(tabs, current, c => c.Label, c => _tabId = c.Id,
                style: Box().PB(1f))
            .Paint(r => ProfilerGui.Fill(r.BottomPartPixels(1f), ProfilerGui.Divider));
    }

    /// <summary>The open tab.</summary>
    private void DrawContent(UIBranch b, object t, TabWorker? tab)
    {
        if (tab == null) return;

        // A fresh id per tab, so one tab's nodes and state never leak into another's.
        b.Div(b2 => tab.Draw(b2, t, this),
            style: Column(GenUI.GapTiny).OverflowYAuto().Flex1().MinH(0f).P(GenUI.GapSmall),
            id: "tab:" + tab.Id);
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
            style: Row(GenUI.GapTiny).P(GenUI.GapSmall).PB(GenUI.GapTiny));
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
                    style: Box().TextColor(ColoredText.SubtleGrayColor).PX(GenUI.GapTiny));
            }
        }, style: Box().Gap(GenUI.GapTiny).M(GenUI.GapSmall).MT(0f));
    }
}