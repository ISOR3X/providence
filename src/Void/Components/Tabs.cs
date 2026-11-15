using System.Runtime.CompilerServices;
using UnityEngine;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    // Not modified after this: styles passed to Div are merged over it into new ones.
    private static readonly Style TabsStyle = Row();

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A row of tabs: ghost buttons, with the <paramref name="selected" /> one soft. The caller owns which tab is
        ///     selected; <paramref name="onSelect" /> reports a click. Tabs are told apart by their label, so two tabs of
        ///     one row must not share one.
        /// </summary>
        public UINode Tabs<T>(IReadOnlyList<T> tabs, T? selected, Func<T, string> label, Action<T> onSelect, Action<Rect>? draw = null, 
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            return branch.Div(row =>
            {
                foreach (var tab in tabs)
                {
                    var t = tab;
                    var text = label(t);
                    row.Button(text,
                        variant: EqualityComparer<T>.Default.Equals(t, selected)
                            ? ComponentVariant.Soft
                            : ComponentVariant.Ghost,
                        size: ComponentSize.Default, onClick: _ => onSelect(t), id: "tab:" + text);
                }
            }, style: style == null ? TabsStyle : style.Merge(TabsStyle), draw: draw, id: key);
        }
    }
}
