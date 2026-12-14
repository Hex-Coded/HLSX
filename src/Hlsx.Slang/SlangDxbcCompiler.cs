using System.Runtime.InteropServices;
using ShaderUI.Core.Compilation.Slang;

namespace Hlsx.Slang;

/// <summary>Compiles prepared shader source to DXBC; does not create GPU resources.</summary>
public static class SlangDxbcCompiler
{
    public const string EmitterIdentity = "d3dcompiler_47.D3DCompile";

    public static ReadOnlyMemory<byte> CompilePixel(string source, string entryPoint, string profile, int flags) => Compile(source, entryPoint, profile, flags, SlangNativeApi.FragmentStage);

    public static ReadOnlyMemory<byte> CompileVertex(string source, string entryPoint, string profile, int flags) => Compile(source, entryPoint, profile, flags, SlangNativeApi.VertexStage);

    public static ReadOnlyMemory<byte> CompileCompute(string source, string entryPoint, string profile, int flags) => Compile(source, entryPoint, profile, flags, SlangNativeApi.ComputeStage);

    /// <summary>Raw HLSL bytecode emission, also used for reference and parity compilation.</summary>
    public static ReadOnlyMemory<byte> CompileHlsl(string source, string entryPoint, string profile, int flags)
    {
        source ??= string.Empty;
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
        if(profile is null)
            throw new ArgumentNullException(nameof(profile));
        if(string.IsNullOrWhiteSpace(profile))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(profile));
        if(!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("DXBC emission requires the Windows D3DCompiler runtime.");
        return D3dCompiler.Compile(source, entryPoint, profile, flags);
    }

    static ReadOnlyMemory<byte> Compile(string source, string entryPoint, string profile, int flags, uint stage)
    {
        source ??= string.Empty;
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
        if(profile is null)
            throw new ArgumentNullException(nameof(profile));
        if(string.IsNullOrWhiteSpace(profile))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(profile));

        (string stageName, string profilePrefix) = stage switch
        {
            SlangNativeApi.FragmentStage => ("pixel", "ps_"),
            SlangNativeApi.VertexStage => ("vertex", "vs_"),
            SlangNativeApi.ComputeStage => ("compute", "cs_"),
            _ => throw new NotSupportedException($"D3D11 Slang compilation does not support stage '{stage}'.")
        };
        if(!profile.StartsWith(profilePrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Native Slang {stageName} backend cannot compile non-{stageName} profile '{profile}'.");
        if(!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("DXBC emission requires the Windows D3DCompiler runtime.");

        SlangNativeRuntime runtime = SlangNativeRuntime.GetRequiredRuntime();
        SlangNativeEmissionResult emission = stage switch
        {
            SlangNativeApi.FragmentStage => runtime.EmitPixelHlsl(source, entryPoint, profile, SlangNativeSourceLanguage.Slang),
            SlangNativeApi.VertexStage => runtime.EmitVertexHlsl(source, entryPoint, profile, SlangNativeSourceLanguage.Slang),
            SlangNativeApi.ComputeStage => runtime.EmitComputeHlsl(source, entryPoint, profile, SlangNativeSourceLanguage.Slang),
            _ => throw new NotSupportedException($"D3D11 Slang compilation does not support stage '{stage}'.")
        };
        if(!emission.Succeeded || string.IsNullOrWhiteSpace(emission.GeneratedHlsl))
        {
            string diagnostics = string.IsNullOrWhiteSpace(emission.Diagnostics) ? "Slang failed without diagnostics." : emission.Diagnostics;
            throw new InvalidOperationException($"Native Slang {stageName} compilation failed.{Environment.NewLine}{diagnostics}");
        }

        try
        {
            return CompileHlsl(emission.GeneratedHlsl, entryPoint, profile, flags);
        }
        catch(Exception exception)
        {
            string diagnostics = string.IsNullOrWhiteSpace(emission.Diagnostics) ? "" : Environment.NewLine + emission.Diagnostics;
            throw new InvalidOperationException($"Slang generated HLSL, but the D3D11 bytecode emitter failed ({stageName}).{Environment.NewLine}{exception.Message}{diagnostics}", exception);
        }
    }
}
