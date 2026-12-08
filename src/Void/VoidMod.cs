using System.Runtime.InteropServices;
using Verse;
using Void.Dev.Tests;
using Void.Native;

namespace Void;

public class VoidMod : Mod
{
    public static string ModName = "Void";
    public static VoidSettings Settings = new();

    /// <summary>
    ///     Whether the native library loaded, matches this build and was set up. Until it is, no native call is made:
    ///     a <see cref="UITree" /> then draws a notice instead of its view.
    /// </summary>
    public static bool NativeReady { get; private set; }

    public VoidMod(ModContentPack content) : base(content)
    {
        ModName = content.Name;
        if (LoadNativeLibrary(content.RootDir, "void_native")) InitializeVoidNative();

        Settings = GetSettings<VoidSettings>();
        if (TestRunner.Requested) TestRunner.Install();
    }

    private static bool LoadNativeLibrary(string modRoot, string name)
    {
        string path;
        IntPtr handle;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            path = Path.Combine(modRoot, "Native", "win-x64", $"{name}.dll");
            handle = LoadLibraryW(path);
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            path = Path.Combine(modRoot, "Native", "linux-x64", $"lib{name}.so");
            handle = Dlopen(path, 2 /* RTLD_NOW */);
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            path = Path.Combine(modRoot, "Native", "osx-arm64", $"lib{name}.dylib");
            handle = Dlopen(path, 2 /* RTLD_NOW */);
        }
        else
        {
            Log.Error($"[{ModName}] Unknown OS: {name} native library not loaded.");
            return false;
        }

        if (handle == IntPtr.Zero)
        {
            Log.Error($"[{ModName}] Could not load {name} from {path}.");
            return false;
        }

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

    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "LoadLibraryW")]
    private static extern IntPtr LoadLibraryW([MarshalAs(UnmanagedType.LPWStr)] string lpFileName);

    [DllImport("libdl.so", EntryPoint = "dlopen")]
    private static extern IntPtr Dlopen(string filename, int flags);
}