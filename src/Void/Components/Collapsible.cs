using System.Runtime.CompilerServices;
using RimWorld;
using Verse;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private static readonly Style CollapsibleHeaderStyle =
        Box().JustifyBetween().Gap(GenUI.GapSmall).PadX(GenUI.GapTiny).ItemsCenter();

    private static readonly Style CollapsibleBaseStyle = Column();

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A section with a title that shows or hides its content when clicked. The caller owns whether it is
        ///     <paramref name="open" />; <paramref name="onToggle" /> reports the new value.
        /// </summary>
        public void Collapsible(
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

            branch.Div(b =>
            {
                var header = b.Div(inner =>
                    {
                        inner.Text(title, Box().Font(GameFont.Tiny));
                        inner.Text(open ? "▼" : "◀");
                    }, disabled ? null : r =>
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
            }, style: resolvedStyle, id: key);
        }

        /// <summary>
        ///     The same, remembering whether it is open itself.
        /// </summary>
        public void Collapsible(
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
            var state = branch.UpsertState(key, () => new CollapsibleState { Open = defaultOpen });

            branch.Collapsible(state.Open, f => state.Open = f, title, content, disabled, style, key);
        }
    }

    private sealed class CollapsibleState
    {
        public bool Open;
    }
}