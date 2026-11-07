using HarmonyLib;
using UnityEngine;
using Verse;

namespace Providence;

// Thing.GetGizmos is virtual, but the vanilla overrides (ThingWithComps, Building, Pawn, ...) all call base,
// so patching the base method covers every thing. Overrides in other mods that skip base are not covered.
[HarmonyPatch(typeof(Thing), nameof(Thing.GetGizmos))]
static class Patch_Thing_Gizmos
{
    static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Thing __instance)
    {
        foreach (var g in __result) yield return g;

        // if (!DebugSettings.ShowDevGizmos) yield break;

        yield return new Command_Action
        {
            defaultLabel = "Open editor",
            defaultDesc = "Open the editor on this " + (__instance is Pawn ? "pawn." : "thing."),
            action = () =>
            {
                Find.WindowStack.TryRemove(typeof(Window_Editor));
                Find.WindowStack.Add(new Window_Editor(__instance));
            },
        };
    }
}
