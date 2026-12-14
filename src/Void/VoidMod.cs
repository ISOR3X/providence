using System.Runtime.InteropServices;
using Verse;
using Void.Dev.Tests;
using Void.Native;

namespace Void;

public class VoidMod : Mod
{
    public static string ModName = "Void";
    public static VoidSettings Settings = new();

    public VoidMod(ModContentPack content) : base(content)
    {
        ModName = content.Name;
        if (LoadNativeLibrary(content.RootDir, "void_native")) InitializeVoidNative();

        Settings = GetSettings<VoidSettings>();
        if (TestRunner.Requested) TestRunner.Install();
    }

    /// <summary>
    ///     Whether the native library loaded, matches this build and was set up. Until it is, no native call is made:
    ///     a <see cref="UITree" /> then draws a notice instead of its view.
    /// </summary>
    public static bool NativeReady { get; private set; }

    private static bool LoadNativeLibrary(string modRoot, string name)
    {
        string path;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            path = Path.Combine(modRoot, "Native", "win-x64", $"{name}.dll");
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            path = Path.Combine(modRoot, "Native", "linux-x64", $"lib{name}.so");
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            path = Path.Combine(modRoot, "Native", "osx-arm64", $"lib{name}.dylib");
        }
        else
        {
            Log.Error($"[{ModName}] Unknown OS: {name} native library not loaded.");
            return false;
        }

        // NativeLibrary wraps LoadLibrary/dlopen for us. Importing dlopen from "libdl.so" by hand fails on current
        // Linux distros, where glibc 2.34+ folded libdl into libc and only ships libdl.so.2.
        if (!NativeLibrary.TryLoad(path, out var handle))
        {
            Log.Error($"[{ModName}] Could not load {name} from {path}.");
            return false;
        }

        // Make the [DllImport("void_native")] calls resolve to this exact handle instead of probing by name.
        NativeLibrary.SetDllImportResolver(typeof(VoidMod).Assembly,
            (libraryName, _, _) => libraryName == name ? handle : IntPtr.Zero);

        Log.Message($"[{ModName}] Loaded {name}: handle={handle}");
        return true;
    }

    private static void InitializeVoidNative()
    {
        try
        {
            var mismatch = NativeMethods.VerifyAbi();
            if (mismatch != null)
            {
                Log.Error($"[{ModName}] void_native does not match this build of Void ({mismatch}). UI will not work.");
                return;
            }

            Measurer.Install();
            NativeReady = true;
        }
        catch (Exception e)
        {
            Log.Error($"[{ModName}] Initializing void_native failed: {e}");
        }
    }
}