using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private const float SplitterWidth = 6f;

    private static readonly Style SplitterStyle = Box().Width(SplitterWidth).FlexNone().HeightFull();

    extension(UIBranch branch)
    {
        /// <summary>
        ///     A vertical divider that resizes the panel next to it by dragging. Put it in a row between the panel and the
        ///     rest. The caller owns the panel's <paramref name="size" /> and applies it to the panel's width;
        ///     <paramref name="onChange" /> reports the new one while dragging, clamped to
        ///     [<paramref name="min" />, <paramref name="max" />].
        ///     <para>
        ///         By default the panel is left of the splitter, so dragging right grows it. Set
        ///         <paramref name="panelAfter" /> for a panel on the right.
        ///     </para>
        ///     <para>
        ///         The new size shows up the next frame (the tree is already built when the drag is handled). A panel width
        ///         is a style, and styles are never freed, so round the size or use a <see cref="StyleCache{TKey}" />
        ///         keyed on whole pixels.
        ///     </para>
        /// </summary>
        public UINode Splitter(
            float size,
            Action<float> onChange,
            float min = 0f,
            float max = float.MaxValue,
            bool panelAfter = false,
            Style? style = null,
            string? id = null,
            [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            var state = branch.UpsertState(key, () => new SplitterState());

            return branch.Div(draw: r =>
                {
                    var e = Event.current;
                    var controlId = GUIUtility.GetControlID(FocusType.Passive);
                    var dragging = GUIUtility.hotControl == controlId;

                    var divider = new Rect(r.center.x, r.y, 1f, r.height);
                    using (new GUIColor(Widgets.SeparatorLineColor)) GUI.DrawTexture(divider, BaseContent.WhiteTex);
                    if (dragging || Mouse.IsOver(r)) Widgets.DrawHighlight(r);

                    switch (e.GetTypeForControl(controlId))
                    {
                        case EventType.MouseDown when e.button == 0 && Mouse.IsOver(r):
                            // Measured from where the drag began rather than summing deltas, so clamping does not drift.
                            GUIUtility.hotControl = controlId;
                            state.StartMouse = e.mousePosition.x;
                            state.StartSize = size;
                            e.Use();
                            break;
                        case EventType.MouseDrag when dragging:
                            var delta = e.mousePosition.x - state.StartMouse;
                            var next = Mathf.Clamp(state.StartSize + (panelAfter ? -delta : delta), min, max);
                            if (!Mathf.Approximately(next, size)) onChange(next);
                            e.Use();
                            break;
                        case EventType.MouseUp when dragging:
                            GUIUtility.hotControl = 0;
                            e.Use();
                            break;
                    }
                }, style: style == null ? SplitterStyle : style.Merge(SplitterStyle), id: key);
        }
    }

    private sealed class SplitterState
    {
        public float StartMouse;
        public float StartSize;
    }
}
