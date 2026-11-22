using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Providence;

[DefOf]
public static class ProvidenceKeyBindingDefOf
{
    public static KeyBindingDef Providence_ToggleEditor = null!;

    static ProvidenceKeyBindingDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(ProvidenceKeyBindingDefOf));
    }
}

/// <summary>
///     The vanilla dev toolbar is an ImmediateWindow on the GameUI layer, which full-screen pages (Create character,
///     world generation) absorb input in front of, so its buttons can't be clicked there. Two ways in that work anyway:
///     a hotkey (the vanilla dev hotkeys are polled before any window sees the event), and an editor button in our own
///     window on the Super layer, placed beside the toolbar.
/// </summary>
[HarmonyPatch(typeof(DebugWindowsOpener), nameof(DebugWindowsOpener.DevToolStarterOnGUI))]
internal static class Patch_DevHotkeys
{
    private const int ButtonWindowId = 1593759362; // vanilla's toolbar uses ...361
    private const float ToolbarHeight = 25f;
    private const float ToolbarTop = 3f;
    private const float IconSize = 24f;
    private const float ButtonWidth = 25f;
    private const float Gap = 4f;

    private static void Postfix(float ___widgetRowFinalX)
    {
        if (!Prefs.DevMode) return;

        if (ProvidenceKeyBindingDefOf.Providence_ToggleEditor.KeyDownEvent)
        {
            Window_Editor.Open();
            Event.current.Use();
        }

        // Same placement as the toolbar's own rect (see DebugWindowsOpener.DevToolStarterOnGUI), just to its right.
        var toolbarX = UI.screenWidth * 0.5f - ___widgetRowFinalX * 0.5f;
        var rect = new Rect(toolbarX + ___widgetRowFinalX + Gap, ToolbarTop, ButtonWidth, ToolbarHeight).Rounded();
        Find.WindowStack.ImmediateWindow(ButtonWindowId, rect, WindowLayer.Super, DrawButton, false,
            shadowAlpha: 0f);
    }

    private static void DrawButton()
    {
        // Same as the toolbar's own icons (WidgetRow.ButtonIcon): a 24px icon in the 25px-high row.
        var rect = new Rect(0f, 0f, ButtonWidth, ToolbarHeight);

        // Placeholder icon until Providence has one of its own.
        MouseoverSounds.DoRegion(rect);
        if (Widgets.ButtonImage(rect.ContractedBy((ToolbarHeight - IconSize) / 2f), TexButton.OpenDebugActionsMenu))
            Window_Editor.Open();
        TooltipHandler.TipRegion(rect,
            $"Open the Providence editor.\n\nHotkey: {ProvidenceKeyBindingDefOf.Providence_ToggleEditor.MainKeyLabel}");
    }
}
