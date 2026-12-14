using System.Runtime.InteropServices;
using System.Text;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Slang;
using ShaderUI.Core.Compilation.Slang;

namespace Hlsx.Compiler;

internal static class ShaderCompilation
{
    const int DefaultD3dCompilerFlags = 0;

    internal static bool IsOrdinaryShader(HlsxDocument document) => document.VertexStage == null && document.MeshStage == null && !document.PassGraph.HasPasses && document.PassGraph.Textures.Count == 0;

    internal static HlsxCompilationResult CompileDocument(HlsxDocument document, ShaderTarget target, string entryPoint, HlsxCompilationContext context)
    {
        if(IsOrdinaryShader(document))
        {
            // Replace only diagnostics tied to the conventional graphics roots.
            context.AddLanguageDiagnostics(document.Diagnostics.Where(diagnostic => diagnostic.Code != Hlsx.Language.Diagnostics.HlsxDiagnosticCodes.StandardLibraryStageUnavailable));
            context.AddLanguageDiagnostics(Hlsx.Language.StandardLibrary.HlsxStandardLibraryTransform.ValidateEntryPointStage(document.Source, entryPoint, context.StageMask));
        }
        else
            context.AddLanguageDiagnostics(document.Diagnostics);
        if(context.HasErrors)
            return new(target, entryPoint, HlsxCompilationStatus.ShaderError, null, context);
        byte[]? code = Compile(document, target, entryPoint, context);
        return new(target, entryPoint, code != null ? HlsxCompilationStatus.Success : HlsxCompilationStatus.ShaderError, code, context);
    }

    public static byte[]? Compile(HlsxDocument document, ShaderTarget target, string entryPoint, HlsxCompilationContext context)
    {
        if(!IsOrdinaryShader(document))
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "UNSUPPORTED_SHADER", "This compiler version compiles one ordinary entry point at a time. Generated geometry, mesh and multipass shaders can be inspected but need a dedicated compilation plan.");
            return null;
        }
        if(target == ShaderTarget.GlslEs)
        {
            if(context.Stage != ShaderStage.Pixel)
            {
                context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "UNSUPPORTED_STAGE", "WebGL export currently supports fragment bundles only. Vertex export requires a linked graphics pipeline; WebGL 2 has no compute stage.");
                return null;
            }
            return WebGlShaderCompilation.Compile(document, entryPoint, context);
        }

        HlsxBackendSource prepared = HlsxSourcePreparation.PrepareForFlatStorageBackend(document.Source, true, entryPoint, context.StageMask);
        return EmitPrepared(prepared.Source, target, entryPoint, context);
    }

    internal static byte[]? EmitPrepared(string preparedSource, ShaderTarget target, string entryPoint, HlsxCompilationContext context, bool captureResourceLayout = false)
    {
        if(target == ShaderTarget.Dxbc && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("DXBC emission requires the Windows D3DCompiler runtime.");
        SlangNativeRuntime runtime = SlangNativeRuntime.GetRequiredRuntime();
        ShaderStage stage = context.Stage;
        if(captureResourceLayout)
        {
            if(stage != ShaderStage.Pixel)
                throw new ArgumentException("Resource layout capture currently supports pixel entries.");
            SlangNativeResourceEmissionResult emitted = runtime.EmitPixelWithResourceLayout(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang, ToNativeGraphicsTarget(target), context.CaptureReflection);
            context.NativeDiagnostics = emitted.Diagnostics;
            if(emitted.Succeeded && emitted.Code is { Length: > 0 })
            {
                context.DeclaredResourceBindings = emitted.ResourceBindings;
                if(context.CaptureReflection)
                    context.Reflection = ReflectNativeArtifact(target, emitted.ProgramLayout ?? throw new InvalidOperationException("Slang returned no requested program layout."), runtime.LibraryPath, stage, emitted.Code);
                return emitted.Code;
            }
            context.Error(HlsxCompilerDiagnosticOrigin.Slang, "COMPILATION_FAILED", "Native shader compilation or target resource reflection failed. See native diagnostics.");
            return null;
        }
        if(context.CaptureReflection && target != ShaderTarget.Spirv)
        {
            string profile = GetHlslProfile(stage);
            SlangNativeShaderStage nativeStage = stage switch
            {
                ShaderStage.Pixel => SlangNativeShaderStage.Pixel,
                ShaderStage.Vertex => SlangNativeShaderStage.Vertex,
                ShaderStage.Compute => SlangNativeShaderStage.Compute,
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            SlangNativeResourceEmissionResult emitted = runtime.EmitWithReflection(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang, ToNativeGraphicsTarget(target), nativeStage, profile);
            context.NativeDiagnostics = emitted.Diagnostics;
            if(!emitted.Succeeded || emitted.Code is not { Length: > 0 } || emitted.ProgramLayout == null)
            {
                context.Error(HlsxCompilerDiagnosticOrigin.Slang, "REFLECTION_FAILED", "Native shader compilation or requested program reflection failed. See native diagnostics.");
                return null;
            }
            byte[] code = target == ShaderTarget.Dxbc ? CompileDxbc(Encoding.UTF8.GetString(emitted.Code), entryPoint, profile) : emitted.Code;
            context.Reflection = ReflectNativeArtifact(target, emitted.ProgramLayout, runtime.LibraryPath, stage, code);
            return code;
        }
        if(target is ShaderTarget.Hlsl or ShaderTarget.Dxbc)
        {
            string profile = GetHlslProfile(stage);
            SlangNativeEmissionResult result = stage switch
            {
                ShaderStage.Pixel => runtime.EmitPixelHlsl(preparedSource, entryPoint, profile, SlangNativeSourceLanguage.Slang),
                ShaderStage.Vertex => runtime.EmitVertexHlsl(preparedSource, entryPoint, profile, SlangNativeSourceLanguage.Slang),
                ShaderStage.Compute => runtime.EmitComputeHlsl(preparedSource, entryPoint, profile, SlangNativeSourceLanguage.Slang),
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            context.NativeDiagnostics = result.Diagnostics;
            if(result.Succeeded && !string.IsNullOrWhiteSpace(result.GeneratedHlsl))
            {
                if(target == ShaderTarget.Hlsl)
                    return Encoding.UTF8.GetBytes(result.GeneratedHlsl);
                return CompileDxbc(result.GeneratedHlsl, entryPoint, profile);
            }
        }
        else if(target == ShaderTarget.Spirv)
        {
            SlangNativeBinaryEmissionResult result = stage switch
            {
                ShaderStage.Pixel => runtime.EmitPixelSpirv(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                ShaderStage.Vertex => runtime.EmitVertexSpirv(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                ShaderStage.Compute => runtime.EmitComputeSpirv(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            context.NativeDiagnostics = result.Diagnostics;
            if(result.Succeeded && result.Code is { Length: > 0 })
            {
                if(context.CaptureReflection)
                    context.Reflection = HlsxProgramReflection.FromSpirv(stage, result.Code);
                return result.Code;
            }
        }
        else if(target == ShaderTarget.Dxil)
        {
            SlangNativeBinaryEmissionResult result = stage switch
            {
                ShaderStage.Pixel => runtime.EmitPixelDxil(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                ShaderStage.Vertex => runtime.EmitVertexDxil(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                ShaderStage.Compute => runtime.EmitComputeDxil(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            context.NativeDiagnostics = result.Diagnostics;
            if(result.Succeeded && result.Code is { Length: > 0 })
                return result.Code;
        }
        else if(target == ShaderTarget.Glsl)
        {
            SlangNativeGlslEmissionResult result = stage switch
            {
                ShaderStage.Pixel => runtime.EmitPixelGlsl(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                ShaderStage.Vertex => runtime.EmitVertexGlsl(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                ShaderStage.Compute => runtime.EmitComputeGlsl(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            context.NativeDiagnostics = result.Diagnostics;
            if(result.Succeeded && !string.IsNullOrWhiteSpace(result.GeneratedGlsl))
                return Encoding.UTF8.GetBytes(result.GeneratedGlsl);
        }
        else if(target is ShaderTarget.Metal or ShaderTarget.Wgsl)
        {
            SlangNativeTextEmissionResult result = (target, stage) switch
            {
                (ShaderTarget.Metal, ShaderStage.Pixel) => runtime.EmitPixelMetal(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                (ShaderTarget.Metal, ShaderStage.Vertex) => runtime.EmitVertexMetal(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                (ShaderTarget.Metal, ShaderStage.Compute) => runtime.EmitComputeMetal(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                (ShaderTarget.Wgsl, ShaderStage.Pixel) => runtime.EmitPixelWgsl(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                (ShaderTarget.Wgsl, ShaderStage.Vertex) => runtime.EmitVertexWgsl(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                (ShaderTarget.Wgsl, ShaderStage.Compute) => runtime.EmitComputeWgsl(preparedSource, entryPoint, SlangNativeSourceLanguage.Slang),
                _ => throw new ArgumentOutOfRangeException(nameof(stage))
            };
            context.NativeDiagnostics = result.Diagnostics;
            if(result.Succeeded && !string.IsNullOrWhiteSpace(result.GeneratedSource))
                return Encoding.UTF8.GetBytes(result.GeneratedSource);
        }
        else
            throw new ArgumentOutOfRangeException(nameof(target));
        context.Error(HlsxCompilerDiagnosticOrigin.Slang, "COMPILATION_FAILED", "Native shader compilation failed. See native diagnostics.");
        return null;
    }

    static HlsxProgramReflection ReflectNativeArtifact(ShaderTarget target, SlangProgramLayout layout, string slangLibraryPath, ShaderStage stage, byte[] code) =>
        target is ShaderTarget.Dxbc or ShaderTarget.Dxil
            ? HlsxProgramReflection.FromDirectX(target, layout, slangLibraryPath, (stage, code))
            : HlsxProgramReflection.FromDeclared(target, layout);

    internal static string GetHlslProfile(ShaderStage stage) => stage switch
    {
        ShaderStage.Pixel => HlsxConventions.Shader.PixelShaderProfile,
        ShaderStage.Vertex => HlsxConventions.Shader.VertexShaderProfile,
        ShaderStage.Compute => "cs_5_0",
        _ => throw new ArgumentOutOfRangeException(nameof(stage))
    };

    internal static SlangNativeGraphicsTarget ToNativeGraphicsTarget(ShaderTarget target) => target switch
    {
        ShaderTarget.Hlsl or ShaderTarget.Dxbc => SlangNativeGraphicsTarget.Hlsl,
        ShaderTarget.Spirv => SlangNativeGraphicsTarget.Spirv,
        ShaderTarget.Dxil => SlangNativeGraphicsTarget.Dxil,
        ShaderTarget.Glsl => SlangNativeGraphicsTarget.Glsl,
        ShaderTarget.Metal => SlangNativeGraphicsTarget.Metal,
        ShaderTarget.Wgsl => SlangNativeGraphicsTarget.Wgsl,
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };

    internal static byte[] CompileDxbc(string source, string entryPoint, string profile)
    {
        try
        {
            byte[] code = SlangDxbcCompiler.CompileHlsl(source, entryPoint, profile, DefaultD3dCompilerFlags).ToArray();
            if(code.Length != 0)
                return code;
            throw new InvalidOperationException("The DXBC emitter returned no bytecode.");
        }
        catch(Exception exception)
        {
            throw new InvalidOperationException($"Slang generated HLSL, but the DXBC emitter failed.{Environment.NewLine}{exception.Message}", exception);
        }
    }
}
