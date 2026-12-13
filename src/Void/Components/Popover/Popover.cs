using System.Runtime.CompilerServices;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    // Only there to keep the popover's state: what the popover is placed against is the trigger in it.
    private static readonly Style PopoverWrapperStyle = Box().Flex().Shrink(0f);

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A trigger with a panel of its own next to it, in a window of its own: it is not cut off by the window the
        ///     trigger is in and takes no room there. It follows the trigger while that scrolls or moves, and closes on a
        ///     click elsewhere, on Esc, and once the trigger is no longer drawn.
        ///     <code>
        /// b.Popover(
        ///     (t, popover) => t.Button("Rename", onClick: _ => popover.Toggle()),
        ///     (p, popover) => p.Input(pawn.Name, v => pawn.Name = v, autoFocus: true));
        /// </code>
        ///     Nothing opens it by itself: <paramref name="trigger" /> calls the handle. The content is built in the
        ///     popover's own tree, with the context of this branch, so it has state and ids of its own. A popover in it
        ///     opens on top of this one.
        /// </summary>
        /// <param name="trigger">
        ///     Builds what the popover belongs to, and returns the node the popover is placed against.
        /// </param>
        /// <param name="content">Builds what is in the popover; it is kept and run while the popover is open.</param>
        /// <param name="side">Where it goes; the opposite side is taken where it does not fit.</param>
        /// <param name="width">The panel's width; null makes it as wide as its content.</param>
        /// <param name="matchTriggerWidth">
        ///     Makes the panel as wide as the trigger, whatever <paramref name="width" /> says.
        /// </param>
        /// <param name="style">Merged over the style of what wraps the trigger.</param>
        public UINode Popover(Func<UIBranch, PopoverHandle, UINode> trigger,
            Action<UIBranch, PopoverHandle> content, PopoverSide side = PopoverSide.Bottom,
            PopoverAlign align = PopoverAlign.Start, float? width = null, bool matchTriggerWidth = false,
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            PopoverHandle handle = null!;

            return branch.Div(b =>
            {
                handle = b.UpsertState("popover", () => new PopoverHandle());
                (handle.Content, handle.Context) = (content, b.Context);
                (handle.Side, handle.Align) = (side, align);
                (handle.Width, handle.MatchTriggerWidth) = (width, matchTriggerWidth);
                trigger(b, handle).Paint(handle.Track);
            }, style: style == null ? PopoverWrapperStyle : style.Merge(PopoverWrapperStyle), id: key);
        }
    }
}
