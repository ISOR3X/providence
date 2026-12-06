using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private const float VanillaTabMaxWidth = 200f;

    // A pixel less than a tab, so the tabs reach over the top border of what comes after the row.
    private static readonly Style VanillaTabsStyle = Row().Height(TabDrawer.TabHeight - 1f).ItemsStart().FlexNone();

    // Tabs share the row's width up to a maximum, each but the first overlapping the one before it.
    private static readonly Style FirstVanillaTabStyle =
        Box().Flex1().MinWidth(0f).MaxWidth(VanillaTabMaxWidth).Height(TabDrawer.TabHeight);

    private static readonly Style VanillaTabStyle =
        Box().MarginLeft(-TabDrawer.TabHoriztonalOverlap).Merge(FirstVanillaTabStyle);

    // Not modified after this: styles passed to Div are merged over it into new ones.
    private static readonly Style TabsStyle = Row();

    // A segmented control: the buttons sit in a sunken track, which is inset a little around them.
    private static readonly Style SegmentsStyle = Row().SelfStart().Padding(2f);

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A row of tabs, with the <paramref name="selected" /> one soft and the others ghost. The caller owns which
        ///     tab is selected; <paramref name="onSelect" /> reports a click. Tabs are told apart by their label, so two
        ///     tabs of one row must not share one.
        ///     <para>
        ///         <paramref name="variant" /> is the look of the whole control. Ghost is a plain row of buttons, for
        ///         switching between sections. Soft puts them in a sunken track, like the segments of the frame
        ///         profiler, for switching a mode. Solid is the tabs of the game's own windows
        ///         (<see cref="TabDrawer" />), for the top of a panel: put the panel
        ///         (<see cref="Widgets.DrawMenuSection" />) right after this, with no gap, and the selected tab
        ///         opens into it. The selected tab is an <see cref="UINode.Overlay" />, to be on top of its
        ///         neighbors, so a scroll view or clip the row is in does not cut it off. The height of these tabs is
        ///         the game's, so <paramref name="size" /> does not change them.
        ///     </para>
        /// </summary>
        public UINode Tabs<T>(IReadOnlyList<T> tabs, T? selected, Func<T, string> label, Action<T> onSelect,
            ComponentVariant variant = ComponentVariant.Ghost, ComponentSize size = ComponentSize.Default,
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            if (variant == ComponentVariant.Solid) return branch.VanillaTabs(tabs, selected, label, onSelect, style, key);

            var baseStyle = variant == ComponentVariant.Soft ? SegmentsStyle : TabsStyle;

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
                        size: size, onClick: _ => onSelect(t), id: "tab:" + text);
                }
            }, draw: r => variant.DrawTrack(r), style: style == null ? baseStyle : style.Merge(baseStyle), id: key);
        }

        private UINode VanillaTabs<T>(IReadOnlyList<T> tabs, T? selected, Func<T, string> label, Action<T> onSelect,
            Style? style, string key)
        {
            return branch.Div(row =>
            {
                for (var i = 0; i < tabs.Count; i++)
                {
                    var tab = tabs[i];
                    var text = label(tab);
                    var isSelected = EqualityComparer<T>.Default.Equals(tab, selected);
                    var record = new TabRecord(text, null, isSelected);

                    var node = row.Div(draw: r =>
                    {
                        MouseoverSounds.DoRegion(r, SoundDefOf.Mouseover_Tab);
                        using (new TextBlock(GameFont.Small, TextAnchor.MiddleCenter))
                        {
                            record.Draw(r);
                        }
                    }, style: i == 0 ? FirstVanillaTabStyle : VanillaTabStyle, id: "tab:" + text);

                    // The selected tab takes its clicks too, so they do not reach a neighbor under it.
                    node.OnClick(_ =>
                    {
                        if (isSelected) return;
                        SoundDefOf.RowTabSelect.PlayOneShotOnCamera();
                        onSelect(tab);
                    });
                    if (isSelected) node.Overlay();
                }
            }, style: style == null ? VanillaTabsStyle : style.Merge(VanillaTabsStyle), id: key);
        }
    }
}
