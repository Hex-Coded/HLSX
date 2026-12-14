using System.Reflection;
using System.Runtime.InteropServices;

namespace Hlsx.SpirvCross;

// Minimal binding to Khronos's public C API (spirv_cross_c.h). The context
// owns all parsed IR, compiler objects, option objects, strings and remap arrays.
internal static class SpirvCrossNativeApi
{
    const string Library = "hlsx-spirv-cross-c";
    const CallingConvention Convention = CallingConvention.Cdecl;
    internal const int GlslBackend = 1;
    internal const int TakeOwnership = 1;
    internal const int GlslVersion = 8 | 0x2000000;
    internal const int GlslEs = 9 | 0x2000000;

    static readonly object LoadGate = new();
    static IntPtr loadedLibrary;

    static SpirvCrossNativeApi() => NativeLibrary.SetDllImportResolver(typeof(SpirvCrossNativeApi).Assembly, Resolve);

    static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if(name != Library)
            return IntPtr.Zero;
        lock(LoadGate)
        {
            if(loadedLibrary != IntPtr.Zero)
                return loadedLibrary;
            // Native package and upstream SDK builds may use different basenames.
            // Keep one native library reference for the lifetime of this binding.
            foreach(string candidate in new[] { "spirv-cross", "spirv-cross-c-shared", "libspirv-cross", "libspirv-cross-c-shared", "spirv-cross-c", "libspirv-cross-c" })
            {
                if(!NativeLibrary.TryLoad(candidate, assembly, searchPath ?? (DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories), out IntPtr handle))
                    continue;
                if(NativeLibrary.TryGetExport(handle, "spvc_context_create", out _) && NativeLibrary.TryGetExport(handle, "spvc_compiler_get_combined_image_samplers", out _))
                {
                    loadedLibrary = handle;
                    return loadedLibrary;
                }
                NativeLibrary.Free(handle);
            }
            throw new DllNotFoundException("SPIRV-Cross C API native library is unavailable. Restore Silk.NET.SPIRV.Cross.Native and verify that its native assets support the current runtime architecture.");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct CombinedImageSampler
    {
        internal readonly uint CombinedId;
        internal readonly uint ImageId;
        internal readonly uint SamplerId;
    }

    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_context_create(out IntPtr context);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern void spvc_context_destroy(IntPtr context);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern IntPtr spvc_context_get_last_error_string(IntPtr context);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_context_parse_spirv(IntPtr context, [In] uint[] words, nuint wordCount, out IntPtr ir);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_context_create_compiler(IntPtr context, int backend, IntPtr ir, int captureMode, out IntPtr compiler);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_create_compiler_options(IntPtr compiler, out IntPtr options);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_options_set_uint(IntPtr options, int option, uint value);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_options_set_bool(IntPtr options, int option, byte value);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_install_compiler_options(IntPtr compiler, IntPtr options);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_build_dummy_sampler_for_combined_images(IntPtr compiler, out uint samplerId);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_build_combined_image_samplers(IntPtr compiler);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_get_combined_image_samplers(IntPtr compiler, out IntPtr samplers, out nuint count);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern void spvc_compiler_set_name(IntPtr compiler, uint id, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Library, CallingConvention = Convention, ExactSpelling = true)] internal static extern int spvc_compiler_compile(IntPtr compiler, out IntPtr source);
}
