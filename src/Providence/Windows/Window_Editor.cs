using LudeonTK;
using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

internal class Window_Editor : DevWindow, IEditorContext
{
    /// <summary>
    ///     WeakReference so when an object is dropped no exception is raised and instead we can safely handle it.
    /// </summary>
    private static readonly System.WeakReference<object> _editable = new(null!);

    private static readonly HistoryStack _hist = new();

    /// <summary>Static like the history, so what is folded open survives closing and reopening the editor.</summary>
    private static readonly ObjectExplorer _explorer = new();

    /// <summary>Static for the same reason: the sidebar stays hidden when the editor is opened again.</summary>
    private static bool _sidebarOpen = true;

    public Window_Editor()
    {
        closeOnClickedOutside = true;
        // Without a game (main menu) there is nothing real to edit, so show the mock to try out widgets on.
        if (Current.Game == null) Navigate(MockObject.Instance);
        else if (!_editable.TryGetTarget(out _)) Navigate(Current.Game);
    }

    public Window_Editor(object target) : this()
    {
        Navigate(target);
    }

    public override Vector2 InitialSize => Page.StandardSize;

    protected override string Title => "Editor";

    /// <summary>
    ///     So we can pass the window instance easily to sections and such.
    /// </summary>
    public Window Window => this;

    public void Navigate(object to)
    {
        _editable.SetTarget(to);
        _hist.Push(to);
    }

    [DebugAction("Providence", "Open editor", allowedGameStates = AllowedGameStates.Invalid)]
    public static void Open()
    {
        if (Find.WindowStack.IsOpen<Window_Editor>()) Find.WindowStack.TryRemove(typeof(Window_Editor));
        else Find.WindowStack.Add(new Window_Editor());
    }

    public override void DoWindowContents(UIBranch b)
    {
        if (!_editable.TryGetTarget(out var target)) return;

        DrawHeader(b, target);
        DrawBreadCrumbs(b, target);
        b.Div(b2 =>
        {
            if (_sidebarOpen) DrawSidebar(b2, target);
            DrawSections(b2, target);
        }, style: Row(GenUI.GapSmall).Flex1().MinHeight(0f));
    }

    protected override void DrawFooter(UIBranch b)
    {
        b.PanelToggle(PanelSide.Left, _sidebarOpen, open => _sidebarOpen = open,
            _sidebarOpen ? "Hide the explorer" : "Show the explorer");
    }

    private void DrawSections(UIBranch b, object t)
    {
        b.Div(b2 =>
        {
            foreach (var (i, worker) in SectionWorker.ForCategorised(t).SelectMany(g => g).Index())
            {
                // Component state is keyed by call site, and sections that share a base class share their call sites
                // (the style item tables, the thing tables). Each section gets a node of its own to keep them apart:
                // two of them in one parent would otherwise share a table's state, even of another row type.
                var section = worker;
                b2.Div(b3 =>
                {
                    b3.Heading(section.Label, i == 0);
                    section.DrawSectionContents(b3, t, this);
                }, style: Column(), id: section.GetType().FullName);
            }
        }, style: Column().OverflowYAuto().Flex1().MinHeight(0f));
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
        }, style: Row(GenUI.GapTiny));
    }

    private void DrawBreadCrumbs(UIBranch b, object t)
    {
        b.Div(b2 =>
        {
            b2.Button("◀", onClick: _ =>
            {
                var p = _hist.Back();
                if (p != null) _editable.SetTarget(p);
            }, disabled: !_hist.CanGoBack, variant: ComponentVariant.Soft, size: ComponentSize.Small);
            b2.Button("▶", onClick: _ =>
                {
                    var p = _hist.Forward();
                    if (p != null) _editable.SetTarget(p);
                }, disabled: !_hist.CanGoForward, variant: ComponentVariant.Soft, size: ComponentSize.Small,
                style: Box().MarginRight(GenUI.GapSmall));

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
                    }, variant: ComponentVariant.Soft, size: ComponentSize.Small);

                b2.Button(CrumbInfo.Label(e), onClick: _ =>
                {
                    if (e != t) Navigate(e);
                }, variant: ComponentVariant.Soft, size: ComponentSize.Small);
            }
        }, style: Box().Gap(GenUI.GapTiny));
    }
}