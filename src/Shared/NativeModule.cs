using System.Reflection;
using System.Runtime.InteropServices;

namespace Hlsx.Interop;

internal static class NativeModule
{
    const uint SearchDllLoadDir = 0x00000100;
    const uint SearchDefaultDirs = 0x00001000;
#if NETSTANDARD2_1
    const int RtldNow = 2;
#endif

    internal static nint LoadAbsolute(string path)
    {
        if(!Path.IsPathRooted(path))
            throw new ArgumentException("An absolute native library path is required.", nameof(path));
        if(RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return LoadLibraryExW(path, 0, SearchDllLoadDir | SearchDefaultDirs);
#if NETSTANDARD2_1
        if(RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            nint handle = Dlopen(path, RtldNow);
            if(handle == 0)
                throw new DllNotFoundException($"Could not load native library '{path}': {Marshal.PtrToStringAnsi(Dlerror())}");
            return handle;
        }
        throw new PlatformNotSupportedException("Native library loading is supported on Windows and glibc Linux.");
#else
        return NativeLibrary.Load(path);
#endif
    }

    internal static bool TryLoad(string name, Assembly assembly, out nint handle)
    {
#if NETSTANDARD2_1
        bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        bool linux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        if(!windows && !linux)
            throw new PlatformNotSupportedException("Native library loading is supported on Windows and glibc Linux.");
        string[] names = windows ? [name + ".dll", name] : [name + ".so", "lib" + name + ".so", name];
        foreach(string directory in SearchDirectories(assembly, windows))
        {
            foreach(string file in names)
            {
                string path = Path.Combine(directory, file);
                if(!File.Exists(path))
                    continue;
                handle = windows ? LoadLibraryExW(path, 0, SearchDllLoadDir | SearchDefaultDirs) : Dlopen(path, RtldNow);
                if(handle != 0)
                    return true;
            }
        }
        foreach(string file in names)
        {
            handle = windows ? LoadLibraryExW(file, 0, SearchDefaultDirs) : Dlopen(file, RtldNow);
            if(handle != 0)
                return true;
        }
        handle = 0;
        return false;
#else
        return NativeLibrary.TryLoad(name, assembly, DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories, out handle);
#endif
    }

#if NETSTANDARD2_1
    static IEnumerable<string> SearchDirectories(Assembly assembly, bool windows)
    {
        string? nativeDirectories = AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") as string;
        string? assemblyDirectory = Path.GetDirectoryName(assembly.Location);
        string rid = (windows ? "win-" : "linux-") + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        var directories = (nativeDirectories ?? string.Empty).Split(Path.PathSeparator).Concat(new[] { assemblyDirectory, AppContext.BaseDirectory });
        foreach(string? directory in directories.Where(directory => !string.IsNullOrEmpty(directory) && Path.IsPathRooted(directory)).Distinct(windows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))
        {
            yield return directory!;
            yield return Path.Combine(directory!, "runtimes", rid, "native");
        }
    }
#endif

    internal static nint GetExport(nint handle, string name)
    {
#if NETSTANDARD2_1
        nint address = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? GetProcAddress(handle, name) : Dlsym(handle, name);
        if(address == 0)
            throw new EntryPointNotFoundException($"Native library does not export '{name}'.");
        return address;
#else
        return NativeLibrary.GetExport(handle, name);
#endif
    }

    internal static void Free(nint handle)
    {
        if(handle == 0)
            return;
#if NETSTANDARD2_1
        if(RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            FreeLibrary(handle);
        else
            Dlclose(handle);
#else
        NativeLibrary.Free(handle);
#endif
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern nint LoadLibraryExW(string fileName, nint file, uint flags);
#if NETSTANDARD2_1
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
    static extern nint GetProcAddress(nint module, string name);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool FreeLibrary(nint module);
    [DllImport("libdl.so.2", EntryPoint = "dlopen", CallingConvention = CallingConvention.Cdecl)]
    static extern nint Dlopen([MarshalAs(UnmanagedType.LPUTF8Str)] string fileName, int flags);
    [DllImport("libdl.so.2", EntryPoint = "dlsym", CallingConvention = CallingConvention.Cdecl)]
    static extern nint Dlsym(nint module, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport("libdl.so.2", EntryPoint = "dlclose", CallingConvention = CallingConvention.Cdecl)]
    static extern int Dlclose(nint module);
    [DllImport("libdl.so.2", EntryPoint = "dlerror", CallingConvention = CallingConvention.Cdecl)]
    static extern nint Dlerror();
#endif
}
