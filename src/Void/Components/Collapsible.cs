using System.Runtime.CompilerServices;
using RimWorld;
using Verse;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static class CollapsibleComponent
{
    private static readonly Style CollapsibleHeaderStyle =
        Box().JustifyBetween().Gap(GenUI.GapSmall).ItemsCenter();

    private static readonly Style CollapsibleBaseStyle = Column();

    private static void CollapsibleParts(UIBranch b, bool open, Action<bool> onToggle, string title,
        Action<UIBranch> content, bool disabled)
    {
        var header = b.Div(inner =>
            {
                inner.Text(title, Box().Font(GameFont.Tiny));
                inner.Text(open ? "▼" : "◀");
            }, disabled
                ? null
                : r =>
                {
                    Widgets.DrawHighlightIfMouseover(r);
                    MouseoverSounds.DoRegion(r);
                },
            style: CollapsibleHeaderStyle);
        if (!disabled)
            header.OnClick(_ =>
            {
                var sound = open ? SoundDefOf.Tick_High : SoundDefOf.Tick_Low;
                sound.PlayOneShotOnCamera();
                onToggle(!open);
            });
        if (open) content(b);
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A section with a title that shows or hides its content when clicked. The caller owns whether it is
        ///     <paramref name="open" />; <paramref name="onToggle" /> reports the new value.
        /// </summary>
        public UINode Collapsible(
            bool open,
            Action<bool> onToggle,
            string title,
            Action<UIBranch> content,
            bool disabled = false,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            var resolvedStyle = style == null ? CollapsibleBaseStyle : style.Merge(CollapsibleBaseStyle);

            return branch.Div(b => CollapsibleParts(b, open, onToggle, title, content, disabled), style: resolvedStyle,
                id: key);
        }

        /// <summary>
        ///     The same, remembering whether it is open itself.
        /// </summary>
        public UINode Collapsible(
            string title,
            Action<UIBranch> content,
            bool defaultOpen = false,
            bool disabled = false,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            var resolvedStyle = style == null ? CollapsibleBaseStyle : style.Merge(CollapsibleBaseStyle);

            return branch.Div(b =>
            {
                var state = b.UpsertState("open", () => new CollapsibleState { Open = defaultOpen });
                CollapsibleParts(b, state.Open, f => state.Open = f, title, content, disabled);
            }, style: resolvedStyle, id: key);
        }
    }

    private sealed class CollapsibleState
    {
        public bool Open;
    }
}