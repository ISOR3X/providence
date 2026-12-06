using System.Reflection;
using HarmonyLib;
using Verse;

namespace Providence;

public class ProvidenceMod : Mod
{
    public ProvidenceMod(ModContentPack content) : base(content)
    {
        var harmony = new Harmony("com.isorex.providence");
        harmony.PatchAll(Assembly.GetExecutingAssembly());
        if (Bench.BenchRunner.Requested) Bench.BenchRunner.Install();
        if (Void.Dev.Tests.TestRunner.Requested) Tests.TestFixture.Register();
    }
}