using LudeonTK;
using Providence;
using Providence.Components;
using RimWorld;
using UnityEngine;
using Verse;
using Void;
using Void.Components;
using static Void.Styles;

class Window_Editor : Window, IEditorContext
{
    [DebugAction("Providence", "Open editor", allowedGameStates = AllowedGameStates.Invalid)]
    public static void Open()
    {
        if (Find.WindowStack.IsOpen<Window_Editor>()) Find.WindowStack.TryRemove(typeof(Window_Editor));
        else Find.WindowStack.Add(new Window_Editor());
    }

    public override Vector2 InitialSize => Page.StandardSize;
    /// <summary>
    /// WeakReference so when an object is dropped no exception is raised and instead we can safely handle it.
    /// </summary>
    static readonly System.WeakReference<object> _editable = new(null!);
    static readonly HistoryStack _hist = new();
    readonly UITree _tree = new();

    public void Navigate(object to)
    {
        _editable.SetTarget(to);
        _hist.Push(to);
    }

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

    public override void DoWindowContents(Rect inRect)
    {
        if (!_editable.TryGetTarget(out var target)) return;
        _tree.Build(b =>
        {
            DrawHeader(b, target);
            DrawBreadCrumbs(b, target);
            b.Div(b2 =>
            {
                DrawSidebar(b, target);
                DrawSections(b, target);
            // Takes what the header and breadcrumbs leave. Without this the row is as tall as its content, and the
            // scrolling sections inside it never have less room than they need, so they never scroll.
            }, style: Row(GenUI.GapSmall).Flex1().MinHeight(0f));
        }, style: Column(GenUI.GapSmall).SizeFull());
        _tree.Draw(inRect);
    }

    private void DrawSections(UIBranch b, object t)
    {
        b.Div(b2 =>
        {
            foreach (var (i, worker) in SectionWorker.For(t).Index())
            {
                b2.Heading(worker.Label, first: i == 0);
                worker.DrawSectionContents(b2, t, this);
            }
        }, style: Column().OverflowYScroll().Flex1().MinHeight(0f));
    }

    private void DrawSidebar(UIBranch b, object t)
    {
        b.Div(b2 =>
        {
            foreach (var g in SectionWorker.ForCategorised(t))
            {
                b2.Text(g.Key.Label);
                foreach (var sw in g) b2.Text(sw.Label, style: Box().MarginLeft(GenUI.GapSmall));
            }
        }, style: Column().OverflowYScroll().Width(128f).FlexNone().MinHeight(0f));
    }

    private void DrawHeader(UIBranch b, object t)
    {
        var (icon, color) = CrumbInfo.Icon(t);

        b.Div(b2 =>
        {
            b2.Icon(icon ?? Widgets.PlaceholderIconTex, color, size: ComponentSize.Large);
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
            }, disabled: !_hist.CanGoForward, variant: ComponentVariant.Soft, size: ComponentSize.Small, style: Box().MarginRight(GenUI.GapSmall));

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
                                ? new FloatMenuOption(label, () => Navigate(s), iconThing: thing, iconColor: Color.white)
                                : new FloatMenuOption(label, () => Navigate(s), iconTex: icon as Texture2D ?? Widgets.PlaceholderIconTex, iconColor: color));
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
