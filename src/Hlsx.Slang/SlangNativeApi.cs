using System.Runtime.InteropServices;
namespace ShaderUI.Core.Compilation.Slang;
internal static class SlangNativeApi
{
    internal const int ApiVersion = 0;
    internal const string WebGlSpirvProfile = "spirv_1_3";
    // SlangPassThrough values from the pinned native API.
    internal const uint DxcPassThrough = 2;
    internal const uint GlslangPassThrough = 3;
    internal const uint SpirvDisPassThrough = 5;
    internal const uint SpirvOptPassThrough = 11;
    internal const uint VertexStage = 1;
    internal const uint FragmentStage = 5;
    internal const uint ComputeStage = 6;
    internal const uint LoadLibrarySearchDllLoadDir = 0x00000100;
    internal const uint LoadLibrarySearchDefaultDirs = 0x00001000;
    internal const int UnknownReleaseSlot = 2;
    internal const int BlobGetBufferPointerSlot = 3;
    internal const int BlobGetBufferSizeSlot = 4;
    internal const int GlobalCreateSessionSlot = 3;
    internal const int GlobalSetDownstreamCompilerPathSlot = 5;
    internal const int GlobalParseCommandLineArgumentsSlot = 27;
    internal const int SessionCreateCompositeComponentTypeSlot = 6;
    internal const int ComponentGetLayoutSlot = 4;
    internal const int ComponentGetEntryPointCodeSlot = 6;
    internal const int ComponentLinkSlot = 10;
    internal const int ModuleFindAndCheckEntryPointSlot = 25;
    internal static IReadOnlyList<string> BuildSessionArguments(string profile, SlangNativeSourceLanguage sourceLanguage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profile);
        if(sourceLanguage == SlangNativeSourceLanguage.Slang)
        {
            return
            [
                "-lang", "slang",
                "-std", "2026",
                "-matrix-layout-column-major",
                "-preserve-params",
                "-no-mangle",
                "-no-hlsl-pack-constant-buffer-elements",
                "-line-directive-mode", "none",
                "-target", "hlsl",
                "-profile", profile
            ];
        }
        if(sourceLanguage != SlangNativeSourceLanguage.Hlsl)
            throw new ArgumentOutOfRangeException(nameof(sourceLanguage));
        return
        [
            "-lang", "hlsl",
            "-matrix-layout-column-major",
            "-preserve-params",
            "-no-mangle",
            "-no-hlsl-pack-constant-buffer-elements",
            "-line-directive-mode", "none",
            "-target", "hlsl",
            "-profile", profile
        ];
    }
    internal static IReadOnlyList<string> BuildGlslSessionArguments(SlangNativeSourceLanguage sourceLanguage) => BuildTextSessionArguments(sourceLanguage, "glsl", SlangNativeToolchain.GlslProfile);
    internal static IReadOnlyList<string> BuildMetalSessionArguments(SlangNativeSourceLanguage sourceLanguage) => BuildTextSessionArguments(sourceLanguage, "metal");
    internal static IReadOnlyList<string> BuildWgslSessionArguments(SlangNativeSourceLanguage sourceLanguage) => BuildTextSessionArguments(sourceLanguage, "wgsl");
    static IReadOnlyList<string> BuildTextSessionArguments(SlangNativeSourceLanguage sourceLanguage, string target, string? profile = null)
    {
        List<string> arguments = sourceLanguage switch
        {
            SlangNativeSourceLanguage.Slang => ["-lang", "slang", "-std", "2026"],
            SlangNativeSourceLanguage.Hlsl => ["-lang", "hlsl"],
            _ => throw new ArgumentOutOfRangeException(nameof(sourceLanguage))
        };
        arguments.AddRange(["-matrix-layout-column-major", "-preserve-params", "-no-mangle", "-line-directive-mode", "none", "-target", target]);
        if(profile != null)
            arguments.AddRange(["-profile", profile]);
        return arguments;
    }
    internal static IReadOnlyList<string> BuildDxilSessionArguments(SlangNativeSourceLanguage sourceLanguage)
    {
        List<string> arguments = [.. BuildSessionArguments(SlangNativeToolchain.DxilProfile, sourceLanguage)];
        int targetIndex = arguments.IndexOf("-target");
        arguments[targetIndex + 1] = "dxil";
        return arguments;
    }
    internal static IReadOnlyList<string> BuildSpirvSessionArguments(SlangNativeSourceLanguage sourceLanguage)
    {
        List<string> arguments = [];
        if(sourceLanguage == SlangNativeSourceLanguage.Slang)
        {
            arguments.Add("-lang");
            arguments.Add("slang");
            arguments.Add("-std");
            arguments.Add("2026");
        }
        else if(sourceLanguage == SlangNativeSourceLanguage.Hlsl)
        {
            arguments.Add("-lang");
            arguments.Add("hlsl");
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(sourceLanguage));
        }
        arguments.AddRange([
            "-matrix-layout-column-major",
            "-preserve-params",
            "-no-mangle",
            "-line-directive-mode", "none",
            "-target", "spirv",
            "-profile", SlangNativeToolchain.VulkanSpirvProfile,
            "-O3",
            "-fvk-use-dx-layout",
            "-fvk-invert-y",
            "-fvk-b-shift", "0", "all",
            "-fvk-t-shift", "32", "all",
            "-fvk-s-shift", "64", "all",
            "-fvk-u-shift", "96", "all"
        ]);
        return arguments;
    }
    internal static IReadOnlyList<string> BuildWebGlSpirvSessionArguments(int textureBindingShift, int samplerBindingShift, bool hasVertexStage = false)
    {
        List<string> arguments =
        [
            "-lang", "slang", "-std", "2026",
            "-matrix-layout-column-major", "-no-mangle",
            "-line-directive-mode", "none",
            "-target", "spirv", "-profile", WebGlSpirvProfile,
            "-emit-spirv-directly",
            "-fvk-use-gl-layout",
            "-fvk-b-shift", "0", "all",
            "-fvk-t-shift", textureBindingShift.ToString(System.Globalization.CultureInfo.InvariantCulture), "all",
            "-fvk-s-shift", samplerBindingShift.ToString(System.Globalization.CultureInfo.InvariantCulture), "all"
        ];
        if(hasVertexStage)
        {
            // The WebGL generated-geometry draw contract has first vertex and
            // base instance zero. Slang's direct index semantics therefore
            // have the same values as the HLSL system values, without emitting
            // BaseVertex/BaseInstance (which ESSL 300 cannot represent).
            // This is a native WebGL session policy, not a public HLSX syntax
            // change. Preserve the standard semantics on all desktop targets.
            arguments.AddRange([
                "-DSV_VertexID=SV_VulkanVertexID",
                "-DSV_InstanceID=SV_VulkanInstanceID"
            ]);
        }
        return arguments;
    }
    internal static T GetMethod<T>(nint instance, int slot) where T : Delegate
    {
        if(instance == nint.Zero)
            throw new ArgumentException("Slang interface pointer is null.", nameof(instance));
        if(slot < 0)
            throw new ArgumentOutOfRangeException(nameof(slot));
        nint vtable = Marshal.ReadIntPtr(instance);
        if(vtable == nint.Zero)
            throw new InvalidOperationException("Slang interface has a null vtable.");
        nint method = Marshal.ReadIntPtr(vtable, checked(slot * IntPtr.Size));
        if(method == nint.Zero)
            throw new InvalidOperationException($"Slang interface vtable slot {slot} is null.");
        return Marshal.GetDelegateForFunctionPointer<T>(method);
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct SessionDesc
    {
        internal nuint StructureSize;
        internal nint Targets;
        internal nint TargetCount;
        internal uint Flags;
        internal uint DefaultMatrixLayoutMode;
        internal nint SearchPaths;
        internal nint SearchPathCount;
        internal nint PreprocessorMacros;
        internal nint PreprocessorMacroCount;
        internal nint FileSystem;
        internal byte EnableEffectAnnotations;
        internal byte AllowGlslSyntax;
        internal nint CompilerOptionEntries;
        internal uint CompilerOptionEntryCount;
        internal byte SkipSpirvValidation;
        internal static SessionDesc CreateForCommandLineParsing() => new()
        {
            StructureSize = checked((nuint)Marshal.SizeOf<SessionDesc>())
        };
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    internal static extern nint LoadLibraryExW(string fileName, nint file, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate nint GetLayoutDelegate(nint component, nint targetIndex, out nint diagnostics);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate nint GetBuildTagStringDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int CreateGlobalSessionDelegate(nint apiVersion, out nint globalSession);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate nint LoadModuleFromSourceDelegate(nint session, nint moduleName, nint path, nint source, nuint sourceSize, out nint diagnostics);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate uint ReleaseDelegate(nint instance);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void SetDownstreamCompilerPathDelegate(nint globalSession, uint passThrough, nint path);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int ParseCommandLineArgumentsDelegate(nint globalSession, int argc, nint argv, ref SessionDesc sessionDesc, out nint auxiliaryAllocation);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int CreateSessionDelegate(nint globalSession, ref SessionDesc sessionDesc, out nint session);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int FindAndCheckEntryPointDelegate(nint module, nint name, uint stage, out nint entryPoint, out nint diagnostics);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int CreateCompositeComponentTypeDelegate(nint session, nint componentTypes, nint componentTypeCount, out nint compositeComponentType, out nint diagnostics);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int LinkDelegate(nint componentType, out nint linkedComponentType, out nint diagnostics);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate int GetEntryPointCodeDelegate(nint componentType, nint entryPointIndex, nint targetIndex, out nint code, out nint diagnostics);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate nint GetBufferPointerDelegate(nint blob);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate nuint GetBufferSizeDelegate(nint blob);
}
