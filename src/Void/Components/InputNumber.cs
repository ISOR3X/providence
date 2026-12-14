using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Void.Components;

public static class InputNumberComponent
{
    private static float _lastStepSound = -1f;

    /// <summary>
    ///     A text button that fires on click and repeats while held.
    /// </summary>
    private static bool HoldButton(Rect rect, string label, ref HoldRepeat hold, bool disabled, Color color)
    {
        var over = !disabled && Mouse.IsOver(rect);
        using (new TextBlock(GameFont.Tiny, TextAnchor.MiddleCenter))
        using (new GUIColor(disabled ? color with { a = color.a * 0.5f } : over ? GenUI.MouseoverColor : color))
        {
            Widgets.Label(rect, label);
        }

        if (disabled)
        {
            hold.Tick(false);
            return false;
        }

        if (hold.Tick(over && Input.GetMouseButton(0))) return true;

        if (!Widgets.ButtonInvisible(rect)) return false;
        var wasRepeating = hold.Repeated;
        hold.Repeated = false;
        return !wasRepeating;
    }

    private static string FormatNumber(int value, int decimals)
    {
        return decimals == 0
            ? value.ToString()
            : (value / Math.Pow(10, decimals)).ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);
    }

    private static bool TryParseNumber(string text, int decimals, out int value)
    {
        if (decimals == 0) return int.TryParse(text, out value);
        value = 0;
        if (!double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var parsed)) return false;
        value = (int)Math.Round(Math.Max(int.MinValue, Math.Min(int.MaxValue, parsed * Math.Pow(10, decimals))));
        return true;
    }

    private static string FilterNumeric(string input, bool allowNegative, bool allowPoint)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var sb = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++)
        {
            var ch = input[i];
            if (char.IsDigit(ch) || (allowNegative && ch == '-' && i == 0)) sb.Append(ch);
            // A comma is taken for a point, as some keyboards have it.
            else if (allowPoint && ch is '.' or ',') sb.Append('.');
        }

        return sb.ToString();
    }

    /// <summary>
    ///     Plays <paramref name="sound" /> for a step, or <c>ClickReject</c> when the step was refused at min/max.
    ///     Rapid steps (hold-repeat, scrolling) share one throttle, the same one vanilla uses for slider drags.
    /// </summary>
    private static void PlayStepSound(bool changed, SoundDef sound, bool throttle)
    {
        var now = Time.realtimeSinceStartup;
        if (throttle && now <= _lastStepSound + 0.075f) return;
        _lastStepSound = now;
        (changed ? sound : SoundDefOf.ClickReject).PlayOneShotOnCamera();
    }

    extension(UIBranch branch)
    {
        /// <summary>
        ///     Adds a numeric input with incrementing buttons and scroll-to-increment.
        ///     Only numbers are accepted while typing and <paramref name="min" />/<paramref name="max" /> clamping is
        ///     applied on blur, so an intermediate value can be typed through.
        ///     The buttons and the wheel move by <paramref name="step" />, and the wheel by five of them with Shift held.
        ///     <paramref name="onChange" /> fires only when the committed value actually changes.
        ///     With <paramref name="decimals" /> the numbers are fixed point: 250 with two decimals is shown and typed as
        ///     2.5, while <paramref name="value" />, the limits and <paramref name="step" /> stay whole.
        /// </summary>
        public UINode InputNumber(int value, Action<int> onChange, int min = 0, int max = 9999, int step = 1,
            bool disabled = false, ComponentSize size = ComponentSize.Default,
            ComponentVariant variant = ComponentVariant.Solid,
            Style? style = null, int decimals = 0, string? id = null, [CallerFilePath] string? file = null,
            [CallerLineNumber] int line = 0)
        {
            var key = UIBranch.ResolveKey(id, file, line);
            // Both belong to the node, so they are filled in once it exists; the draw callback only runs after that.
            var controlName = "";
            InputNumberState state = null!;

            var baseStyle = InputComponent.InputStyles.Get(size);
            var mergedStyle = style == null ? baseStyle : style.Merge(baseStyle);
            // The spinner keeps its own color: a style color (an aptitude tint, say) is for the number only.
            var color = Color.white;

            UINode node = default;
            node = branch.Div(draw: r =>
            {
                var textColor = node.Style?.color ?? Color.white;
                var spinner = r.RightPartPixels(r.height / 2f);
                spinner.x -= GenUI.GapTiny;

                var (isFocused, effectivelyFocused) = InputComponent.GetFocusState(controlName, r);
                InputComponent.UnfocusOnTab(isFocused);

                // The wheel counts in steps of one, so what it moved by is the number of steps.
                var scrolled = disabled
                    ? value
                    : value + (UIUtility.IncrementWithScroll(r, value, isFocused, 5) - value) * step;
                var scrollFired = scrolled != value;
                if (scrollFired) PlayStepSound(Commit(scrolled), SoundDefOf.DragSlider, true);

                // Both buttons must run every frame: an else-if would skip drawing the lower one on frames the upper fires.
                var upFired = HoldButton(spinner.TopHalf(), "▲", ref state.Up, disabled, color);
                var downFired = HoldButton(spinner.BottomHalf(), "▼", ref state.Down, disabled, color);

                var buttonFired = false;
                if (upFired)
                {
                    PlayStepSound(Commit(value + step),
                        state.Up.Repeated ? SoundDefOf.DragSlider : SoundDefOf.Tick_High,
                        state.Up.Repeated);
                    buttonFired = true;
                }
                else if (downFired)
                {
                    PlayStepSound(Commit(value - step),
                        state.Down.Repeated ? SoundDefOf.DragSlider : SoundDefOf.Tick_Low,
                        state.Down.Repeated);
                    buttonFired = true;
                }

                using (new TextBlock(InputComponent.InputMetrics(size)))
                using (new GUIColor(textColor))
                {
                    // When genuinely focused use the original style, so its focused.background (the
                    // white border) renders naturally. Otherwise the locked style keeps a stray
                    // focus transfer from flashing.
                    var inputStyle = InputComponent.ResolveTextFieldStyle(variant, effectivelyFocused);
                    if (disabled)
                    {
                        // A real text field with GUI.enabled off keeps its background and border (a Label drops them),
                        // gets dimmed by Unity, ignores input, and takes its own control id.
                        var wasEnabled = GUI.enabled;
                        GUI.enabled = false;
                        GUI.TextField(r, state.Buffer, inputStyle);
                        GUI.enabled = wasEnabled;
                    }
                    else
                    {
                        GUI.SetNextControlName(controlName);
                        state.Buffer = GUI.TextField(r, state.Buffer, inputStyle);
                    }
                }

                // A button or the scroll wheel already committed this frame; letting the stale
                // buffer through below would immediately overwrite it.
                if (buttonFired || scrollFired || disabled) return;
                if (isFocused && !effectivelyFocused) InputComponent.Unfocus();

                var buf = FilterNumeric(state.Buffer, min < 0, decimals > 0);
                if (effectivelyFocused)
                {
                    // While focused, keep the raw buffer so it can be typed into freely.
                    state.Buffer = buf;
                    return;
                }

                // On blur: parse and clamp what was typed. An untouched buffer, or one that is not a number, is not an
                // edit: it goes back to the value as it is, so merely drawing never writes (an out-of-range value that
                // is only being looked at stays as it is).
                if (TryParseNumber(buf, decimals, out var parsed) && parsed != value) Commit(parsed);
                else state.Buffer = FormatNumber(value, decimals);
            }, style: mergedStyle, id: key);

            controlName = node.ControlName("VoidInputNumber");
            state = node.UpsertState("input",
                () => new InputNumberState { Seen = value, Buffer = FormatNumber(value, decimals) });

            // Follow the value when it changed from outside. Comparing it to the buffer instead would wipe whatever is
            // being typed at the next build, since a typed number is only committed on blur.
            if (state.Seen != value)
            {
                state.Seen = value;
                state.Buffer = FormatNumber(value, decimals);
            }

            return node;

            // Returns whether the value changed, so a step against min/max can be told apart from a real one.
            bool Commit(int newValue)
            {
                if (disabled) return false;
                var clamped = Mathf.Clamp(newValue, min, max);
                state.Buffer = FormatNumber(clamped, decimals);
                if (clamped == value) return false;
                value = clamped;
                state.Seen = clamped;
                // If the caller ignores onChange, its value will differ from Seen next frame and the widget reverts,
                // which is the correct outcome for a rejected commit.
                onChange(clamped);
                return true;
            }
        }
    }

    /// <summary>
    ///     Text buffer for numeric inputs. This allows us to type "5000" for it to be later clamped to 50 on blur.
    /// </summary>
    private sealed class InputNumberState
    {
        public string Buffer = "";
        public HoldRepeat Down;

        /// <summary>
        ///     The value the buffer was last synced to. Only when the caller's value differs from this did it change
        ///     from outside; a buffer that differs from the value is just being typed in, until it is committed.
        /// </summary>
        public int Seen;

        public HoldRepeat Up;
    }

    /// <summary>
    ///     Hold-repeat timing for a button: fires after an initial delay while held, then at a fixed interval.
    /// </summary>
    private struct HoldRepeat
    {
        private const float InitialDelay = 0.4f;
        private const float Interval = 0.07f;

        private float _heldSince;
        private float _lastRepeat;

        /// <summary>
        ///     True once a repeat fired during the current hold, so the release must not also count as a click.
        /// </summary>
        public bool Repeated;

        public bool Tick(bool held)
        {
            if (!held)
            {
                _heldSince = 0f;
                return false;
            }

            var now = Time.realtimeSinceStartup;
            if (_heldSince == 0f)
            {
                _heldSince = _lastRepeat = now;
                Repeated = false;
                return false;
            }

            if (now - _heldSince < InitialDelay || now - _lastRepeat < Interval) return false;
            _lastRepeat = now;
            Repeated = true;
            return true;
        }
    }
}