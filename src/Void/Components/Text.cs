using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace Void.Components;

public static partial class Components
{
    extension(UIBranch branch)
    {
        public UINode Text(string text, Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            // How it looks is only known once the build is over, so the draw callback asks its node.
            UINode node = default;
            node = branch.Div(context: new LeafContext { text = text }, draw: r =>
            {
                var look = node.TextStyle;
                using (new GUIColor(look.Color))
                using (new TextBlock(look.Font, look.Anchor, look.Wrap))
                {
                    Widgets.Label(r, look.Wrap ? text : text.Truncate(r.width));
                }
            }, style: style, id: key);
            return node;
        }
    }
}