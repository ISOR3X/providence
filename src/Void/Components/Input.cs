using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEngine;
using Verse;
using static Void.Styles;

namespace Void.Components;

public static partial class Components
{
    private const float DefaultInputWidth = 128f;

    /// <summary>
    ///     Locked GUIStyle: all state backgrounds/colors match normal so that spurious focus transfers (e.g. button
    ///     clicks inside the field rect) produce no visual change. Used when the field is not genuinely focused.
    /// </summary>
    private static readonly Dictionary<GameFont, GUIStyle> LockedTextFields = [];

    /// <summary>
    ///     Ghost GUIStyle: no background or border in any state.
    /// </summary>
    private static readonly Dictionary<GameFont, GUIStyle> GhostTextFields = [];

    /// <summary>
    ///     Placeholder GUIStyle: the text field's padding and font without any background, so it lines up with the typed
    ///     text and does not paint the field a second time.
    /// </summary>
    private static readonly Dictionary<GameFont, GUIStyle> PlaceholderStyles = [];

    private static readonly StyleCache<ComponentSize> InputStyles = new(size =>
        Box().Width(DefaultInputWidth).Height(size == ComponentSize.Small ? 20f : UIUtility.ButtonHeight).Shrink(0f)
            .Font(InputMetrics(size)));

    private static GUIStyle ResolvePlaceholderStyle()
    {
        var font = Verse.Text.Font;
        if (PlaceholderStyles.TryGetValue(font, out var style)) return style;
        style = new GUIStyle(Verse.Text.CurTextFieldStyle);
        style.normal.background = null;
        style.focused.background = null;
        style.hover.background = null;
        style.active.background = null;
        style.border = new RectOffset(0, 0, 0, 0);
        return PlaceholderStyles[font] = style;
    }

    /// <summary>Clears keyboard focus. Can be called from any draw callback.</summary>
    private static void Unfocus()
    {
        GUIUtility.keyboardControl = 0;
    }

    /// <summary>
    ///     Tab leaves the focused field instead of doing nothing. It does not move on to the next field. Call it before
    ///     the field is drawn, which would otherwise take the key.
    /// </summary>
    private static void UnfocusOnTab(bool isFocused)
    {
        if (!isFocused || Event.current.type != EventType.KeyDown || Event.current.keyCode != KeyCode.Tab) return;
        Event.current.Use();
        Unfocus();
    }

    private static (bool isFocused, bool effectivelyFocused) GetFocusState(string controlName, Rect r)
    {
        var isFocused = GUI.GetNameOfFocusedControl() == controlName;
        var clickedOutside = Event.current.type == EventType.MouseDown && !Mouse.IsOver(r);
        return (isFocused, isFocused && !clickedOutside);
    }

    private static GUIStyle ResolveTextFieldStyle(ComponentVariant variant, bool focused)
    {
        var font = Verse.Text.Font;

        if (variant == ComponentVariant.Ghost)
        {
            if (GhostTextFields.TryGetValue(font, out var ghost)) return ghost;
            ghost = new GUIStyle(Verse.Text.CurTextFieldStyle);
            ghost.normal.background = null;
            ghost.focused.background = null;
            ghost.hover.background = null;
            ghost.active.background = null;
            ghost.border = new RectOffset(0, 0, 0, 0);
            return GhostTextFields[font] = ghost;
        }

        if (focused) return Verse.Text.CurTextFieldStyle;

        if (LockedTextFields.TryGetValue(font, out var locked)) return locked;
        locked = new GUIStyle(Verse.Text.CurTextFieldStyle);
        locked.focused = new GUIStyleState
            { background = locked.normal.background, textColor = locked.normal.textColor };
        locked.hover = new GUIStyleState { background = locked.normal.background, textColor = locked.normal.textColor };
        locked.active = new GUIStyleState
            { background = locked.normal.background, textColor = locked.normal.textColor };
        return LockedTextFields[font] = locked;
    }

    private sealed class FocusOnceState
    {
        public bool Done;
    }

    private static GameFont InputMetrics(ComponentSize size)
    {
        return size switch
        {
            ComponentSize.Small => GameFont.Tiny,
            ComponentSize.Default => GameFont.Small,
            ComponentSize.Large => GameFont.Medium,
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
        };
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     Adds a text-input leaf. The value passed in is the source of truth every frame;
        ///     <paramref name="autoFocus" /> gives the field keyboard focus the first time it is drawn, once.
        ///     <paramref name="onChange" /> fires from the draw callback with the newly typed value,
        ///     so there is no internal buffer that can drift from it.
        ///     <code>
        /// row.Input(subject.Name, v => subject.Name = v, maxLength: 24);
        /// </code>
        ///     Rejecting an edit is an <c>if</c> in <paramref name="onChange" />: the field keeps its
        ///     previous value, because that is what gets rendered next frame.
        ///     <paramref name="placeholder" /> is drawn dimmed while the field is empty, including while it has focus.
        /// </summary>
        public UINode Input(string value, Action<string> onChange, int? maxLength = null,
            Regex? pattern = null, string? placeholder = null, bool autoFocus = false,
            bool disabled = false, ComponentSize size = ComponentSize.Default,
            ComponentVariant variant = ComponentVariant.Solid,
            Style? style = null, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            // Both belong to the node, so they are filled in once it exists; the draw callback only runs after that.
            var controlName = "";
            FocusOnceState? focusOnce = null;

            var baseStyle = InputStyles.Get(size);
            var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);

            UINode node = default;
            node = branch.Div(draw: r =>
            {
                // Resolved before the field draws so the locked style applies on the click frame.
                var (isFocused, effectivelyFocused) = GetFocusState(controlName, r);
                UnfocusOnTab(isFocused);

                // The field has its own color, set on it or not: it does not take that of the text around it.
                var color = node.Style?.color ?? Color.white;
                var next = value;
                using (new TextBlock(InputMetrics(size)))
                using (new GUIColor(color))
                {
                    var inputStyle = ResolveTextFieldStyle(variant, effectivelyFocused);
                    if (disabled)
                    {
                        // A real text field with GUI.enabled off keeps its background and border (a Label drops them),
                        // gets dimmed by Unity, ignores input, and takes its own control id.
                        var wasEnabled = GUI.enabled;
                        GUI.enabled = false;
                        GUI.TextField(r, value, inputStyle);
                        GUI.enabled = wasEnabled;
                    }
                    else
                    {
                        GUI.SetNextControlName(controlName);
                        next = GUI.TextField(r, value, inputStyle);

                        // Once, the first time it is drawn: the control has to exist before it can be focused.
                        if (focusOnce is { Done: false } && Event.current.type == EventType.Repaint)
                        {
                            GUI.FocusControl(controlName);
                            focusOnce.Done = true;
                        }
                    }

                    if (!placeholder.NullOrEmpty() && next.NullOrEmpty())
                        using (new GUIColor(color with { a = color.a * 0.5f }))
                        {
                            GUI.Label(r, placeholder, ResolvePlaceholderStyle());
                        }
                }

                if (disabled) return;
                if (isFocused && !effectivelyFocused) Unfocus();

                if (next == value) return;
                if (maxLength.HasValue && next.Length > maxLength.Value) return;
                if (pattern != null && !pattern.IsMatch(next)) return;
                onChange(next);
            }, style: mergedStyle, id: key);

            controlName = node.ControlName("VoidInput");
            if (autoFocus) focusOnce = node.UpsertState("focusOnce", () => new FocusOnceState());
            return node;
        }
    }
}