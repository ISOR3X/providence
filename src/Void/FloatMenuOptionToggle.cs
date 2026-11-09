using UnityEngine;
using Verse;
using Verse.Sound;
using RimWorld;

namespace Void;

/// <summary>
///     A float menu option that toggles a setting, with a checkbox on its right. Choosing it does not close the menu,
///     so several can be toggled in one go; the checkbox is drawn from <paramref name="isOn" /> every frame.
/// </summary>
public sealed class FloatMenuOptionToggle : FloatMenuOption
{
    private const float CheckSize = 24f;

    public FloatMenuOptionToggle(string label, Func<bool> isOn, Action<bool> set)
        : base(label, null, extraPartWidth: CheckSize + 4f, playSelectionSound: false)
    {
        extraPartRightJustified = true;
        extraPartOnGUI = r =>
        {
            var check = new Rect(r.x, r.y + (r.height - CheckSize) / 2f, CheckSize, CheckSize);
            GUI.DrawTexture(check, isOn() ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex);
            // The option itself handles the click; the check is only an indicator.
            return false;
        };
        action = () =>
        {
            var on = !isOn();
            (on ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
            set(on);
        };
    }

    public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu floatMenu)
    {
        // The base returns true once chosen, which closes the menu. Toggles keep it open.
        base.DoGUI(rect, colonistOrdering, floatMenu);
        return false;
    }
}
