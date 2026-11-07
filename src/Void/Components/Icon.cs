using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private static readonly StyleCache<ComponentSize> IconStyles = new(size =>
    {
        var iconSize = IconMetrics(size);
        return Box().Size(iconSize, iconSize).SelfCenter().Shrink(0f);
    });

    private static float IconMetrics(ComponentSize size)
    {
        return size switch
        {
            ComponentSize.Small => 18f,
            ComponentSize.Default => 18f,
            ComponentSize.Large => GenUI.SmallIconSize,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }

    extension(UIBranch branch)
    {
        public UINode Icon(Texture icon,
            Color? iconColor = null, ComponentSize size = ComponentSize.Default,
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);

            var baseStyle = IconStyles.Get(size);
            var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

            return branch.Div(draw: r =>
            {
                using (new GUIColor(iconColor ?? Color.white))
                {
                    GUI.DrawTexture(r, icon);
                }
            }, style: mergedStyle, id: key);
        }
    }
}
