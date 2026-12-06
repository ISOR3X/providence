using System.Reflection;
using HarmonyLib;
using Providence.Bench;
using Providence.Tests;
using Verse;

namespace Providence;

public class ProvidenceMod : Mod
{
    public ProvidenceMod(ModContentPack content) : base(content)
    {
        var harmony = new Harmony("com.isorex.providence");
        harmony.PatchAll(Assembly.GetExecutingAssembly());
        if (BenchRunner.Requested) BenchRunner.Install();
        if (TestRunner.Requested) TestFixture.Register();
    }
}