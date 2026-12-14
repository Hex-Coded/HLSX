using System.Runtime.InteropServices;
using Hlsx.Interop;

namespace Hlsx.SpirvCross;

internal sealed class SpirvCrossNativeApi
{
    const CallingConvention Convention = CallingConvention.Cdecl;
    internal const int GlslBackend = 1;
    internal const int TakeOwnership = 1;
    internal const int GlslVersion = 8 | 0x2000000;
    internal const int GlslEs = 9 | 0x2000000;

    static readonly object LoadGate = new();
    static SpirvCrossNativeApi? loadedApi;

    internal static SpirvCrossNativeApi GetRequired()
    {
        lock(LoadGate)
        {
            if(loadedApi is not null)
                return loadedApi;
            foreach(string candidate in new[] { "spirv-cross", "spirv-cross-c-shared", "libspirv-cross", "libspirv-cross-c-shared", "spirv-cross-c", "libspirv-cross-c" })
            {
                if(!NativeModule.TryLoad(candidate, typeof(SpirvCrossNativeApi).Assembly, out nint handle))
                    continue;
                try
                {
                    loadedApi = new SpirvCrossNativeApi(handle);
                    return loadedApi;
                }
                catch(EntryPointNotFoundException)
                {
                    NativeModule.Free(handle);
                }
                catch
                {
                    NativeModule.Free(handle);
                    throw;
                }
            }
            throw new DllNotFoundException("SPIRV-Cross C API native library is unavailable or missing required exports. Restore Silk.NET.SPIRV.Cross.Native and verify that its native assets support the current runtime architecture.");
        }
    }

    SpirvCrossNativeApi(nint handle)
    {
        X Load<X>(string name) where X : Delegate => Marshal.GetDelegateForFunctionPointer<X>(NativeModule.GetExport(handle, name));
        ContextCreate = Load<ContextCreateDelegate>("spvc_context_create");
        ContextDestroy = Load<ContextDestroyDelegate>("spvc_context_destroy");
        ContextGetLastErrorString = Load<ContextGetLastErrorStringDelegate>("spvc_context_get_last_error_string");
        ContextParseSpirv = Load<ContextParseSpirvDelegate>("spvc_context_parse_spirv");
        ContextCreateCompiler = Load<ContextCreateCompilerDelegate>("spvc_context_create_compiler");
        CompilerCreateCompilerOptions = Load<CompilerCreateCompilerOptionsDelegate>("spvc_compiler_create_compiler_options");
        CompilerOptionsSetUint = Load<CompilerOptionsSetUintDelegate>("spvc_compiler_options_set_uint");
        CompilerOptionsSetBool = Load<CompilerOptionsSetBoolDelegate>("spvc_compiler_options_set_bool");
        CompilerInstallCompilerOptions = Load<CompilerInstallCompilerOptionsDelegate>("spvc_compiler_install_compiler_options");
        CompilerBuildDummySamplerForCombinedImages = Load<CompilerBuildDummySamplerForCombinedImagesDelegate>("spvc_compiler_build_dummy_sampler_for_combined_images");
        CompilerBuildCombinedImageSamplers = Load<CompilerBuildCombinedImageSamplersDelegate>("spvc_compiler_build_combined_image_samplers");
        CompilerGetCombinedImageSamplers = Load<CompilerGetCombinedImageSamplersDelegate>("spvc_compiler_get_combined_image_samplers");
        CompilerSetName = Load<CompilerSetNameDelegate>("spvc_compiler_set_name");
        CompilerCompile = Load<CompilerCompileDelegate>("spvc_compiler_compile");
        // The successful module reference is retained for the lifetime of this binding.
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct CombinedImageSampler
    {
        internal readonly uint CombinedId;
        internal readonly uint ImageId;
        internal readonly uint SamplerId;
    }

    [UnmanagedFunctionPointer(Convention)]
    internal delegate int ContextCreateDelegate(out IntPtr context);
    internal readonly ContextCreateDelegate ContextCreate;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate void ContextDestroyDelegate(IntPtr context);
    internal readonly ContextDestroyDelegate ContextDestroy;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate IntPtr ContextGetLastErrorStringDelegate(IntPtr context);
    internal readonly ContextGetLastErrorStringDelegate ContextGetLastErrorString;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int ContextParseSpirvDelegate(IntPtr context, [In] uint[] words, nuint wordCount, out IntPtr ir);
    internal readonly ContextParseSpirvDelegate ContextParseSpirv;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int ContextCreateCompilerDelegate(IntPtr context, int backend, IntPtr ir, int captureMode, out IntPtr compiler);
    internal readonly ContextCreateCompilerDelegate ContextCreateCompiler;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerCreateCompilerOptionsDelegate(IntPtr compiler, out IntPtr options);
    internal readonly CompilerCreateCompilerOptionsDelegate CompilerCreateCompilerOptions;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerOptionsSetUintDelegate(IntPtr options, int option, uint value);
    internal readonly CompilerOptionsSetUintDelegate CompilerOptionsSetUint;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerOptionsSetBoolDelegate(IntPtr options, int option, byte value);
    internal readonly CompilerOptionsSetBoolDelegate CompilerOptionsSetBool;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerInstallCompilerOptionsDelegate(IntPtr compiler, IntPtr options);
    internal readonly CompilerInstallCompilerOptionsDelegate CompilerInstallCompilerOptions;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerBuildDummySamplerForCombinedImagesDelegate(IntPtr compiler, out uint samplerId);
    internal readonly CompilerBuildDummySamplerForCombinedImagesDelegate CompilerBuildDummySamplerForCombinedImages;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerBuildCombinedImageSamplersDelegate(IntPtr compiler);
    internal readonly CompilerBuildCombinedImageSamplersDelegate CompilerBuildCombinedImageSamplers;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerGetCombinedImageSamplersDelegate(IntPtr compiler, out IntPtr samplers, out nuint count);
    internal readonly CompilerGetCombinedImageSamplersDelegate CompilerGetCombinedImageSamplers;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate void CompilerSetNameDelegate(IntPtr compiler, uint id, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    internal readonly CompilerSetNameDelegate CompilerSetName;
    [UnmanagedFunctionPointer(Convention)]
    internal delegate int CompilerCompileDelegate(IntPtr compiler, out IntPtr source);
    internal readonly CompilerCompileDelegate CompilerCompile;
}
