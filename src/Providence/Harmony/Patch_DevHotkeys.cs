using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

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
///     Opens the editor from a hotkey. The vanilla dev hotkeys are polled in DevToolStarterOnGUI before any window sees
///     the event, so this works even where full-screen pages (Create character, world generation) absorb input.
/// </summary>
[HarmonyPatch(typeof(DebugWindowsOpener), nameof(DebugWindowsOpener.DevToolStarterOnGUI))]
internal static class Patch_DevHotkeys
{
    private static void Postfix()
    {
        if (!Prefs.DevMode) return;
        if (!ProvidenceKeyBindingDefOf.Providence_ToggleEditor.KeyDownEvent) return;

        Window_Editor.Open();
        Event.current.Use();
    }
}
