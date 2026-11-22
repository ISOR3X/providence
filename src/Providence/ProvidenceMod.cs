using HarmonyLib;
using Verse;

namespace Providence;

public class ProvidenceMod : Mod
{
    public ProvidenceMod(ModContentPack content) : base(content)
    {
        var harmony = new Harmony("com.isorex.providence");
        harmony.PatchAll();
        if (Bench.BenchRunner.Requested) Bench.BenchRunner.Install();
        if (Tests.TestRunner.Requested) Tests.TestRunner.Install();
    }
}