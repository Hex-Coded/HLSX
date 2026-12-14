using System.Runtime.InteropServices;
using System.Text;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation;
using ShaderUI.Core.Compilation.Slang;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.StandardLibrary;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Slang;
using Hlsx.Language.Vertex;
using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;

namespace Hlsx.Compiler;

internal static class GraphicsShaderCompilation
{
    internal static HlsxGraphicsPipelineCompilationResult CompileGenerated(string source, ShaderTarget target, HlsxCompilationContext context)
    {
        if(string.IsNullOrWhiteSpace(source))
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "EMPTY_SOURCE", "The shader source is empty.");
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        }
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        context.AddLanguageDiagnostics(document.Diagnostics);
        if(context.HasErrors)
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        if(document.VertexStage == null || document.MeshStage != null || document.PassGraph.HasPasses || document.PassGraph.Textures.Count != 0)
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "UNSUPPORTED_SHADER", "This overload requires a single-pass generated vertex declaration. Use explicit entry points for ordinary graphics shaders.");
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        }
        return EmitGraphicsPipeline(document, target, HlsxConventions.Vertex.GeneratedEntryPoint, HlsxConventions.Shader.EntryPoint, context);
    }

    internal static HlsxGraphicsPipelineCompilationResult CompileMesh(string source, ShaderTarget target, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances, HlsxCompilationContext context)
    {
        if(string.IsNullOrWhiteSpace(source))
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "EMPTY_SOURCE", "The shader source is empty.");
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        }
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        context.AddLanguageDiagnostics(document.Diagnostics);
        if(context.HasErrors)
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        if(document.MeshStage is not { } mesh || document.VertexStage != null || document.PassGraph.HasPasses || document.PassGraph.Textures.Count != 0)
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "UNSUPPORTED_SHADER", "Mesh compilation requires a single-pass MeshPixelData shader, optionally with a MeshVertexData deformation function.");
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        }
        // The ordinary document validator recognizes generated vertices, not mesh deformation roots.
        if(mesh.VertexEntryPoint is { } deformationEntry)
            context.AddLanguageDiagnostics(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, deformationEntry, HlsxShaderStageMask.Vertex));
        if(context.HasErrors)
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        if(target == ShaderTarget.GlslEs)
        {
            HlsxGraphicsPipeline? webGlMesh = WebGlShaderCompilation.CompileMeshPipeline(document, mesh, transforms, instances, context);
            return new(target, webGlMesh != null ? HlsxCompilationStatus.Success : HlsxCompilationStatus.ShaderError, webGlMesh, context);
        }
        // Lower authored HLSX before injecting mesh-specific native structures.
        HlsxBackendSource prepared = mesh.VertexEntryPoint is { } vertexEntry
            ? HlsxSourcePreparation.PrepareGraphicsPipelineForFlatStorageBackend(source, vertexEntry, mesh.PixelEntryPoint)
            : HlsxSourcePreparation.PrepareForFlatStorageBackend(source, true, mesh.PixelEntryPoint, HlsxShaderStageMask.Pixel);
        HlsxMeshPreparedHlsl lowered = target == ShaderTarget.Spirv
            ? HlsxHlslMeshSourceTransform.PrepareForSpirv(prepared.Source, mesh, transforms, instances)
            : instances == null
                ? HlsxHlslMeshSourceTransform.Prepare(prepared.Source, mesh, transforms)
                : HlsxHlslMeshSourceTransform.PrepareInstanced(prepared.Source, mesh, transforms, instances);
        HlsxMeshPipelineLayout layout = new(mesh, lowered.Requirements, lowered.VertexBindings, transforms, instances);
        return EmitPreparedGraphicsPipeline(lowered.Source, target, lowered.VertexEntryPoint, lowered.PixelEntryPoint, context, null, layout);
    }

    internal static HlsxGraphicsPipelineCompilationResult EmitGraphicsPipeline(HlsxDocument document, ShaderTarget target, string vertexEntryPoint, string fragmentEntryPoint, HlsxCompilationContext context)
    {
        if(target == ShaderTarget.GlslEs)
        {
            HlsxWebGlPipeline? webGl = WebGlShaderCompilation.CompilePipeline(document, vertexEntryPoint, fragmentEntryPoint, context);
            if(webGl == null)
                return new(target, HlsxCompilationStatus.ShaderError, null, context);
            return new(target, HlsxCompilationStatus.Success, new HlsxGraphicsPipeline(vertexEntryPoint, fragmentEntryPoint, Encoding.UTF8.GetBytes(webGl.VertexSource), Encoding.UTF8.GetBytes(webGl.FragmentSource), webGl, document.VertexStage), context);
        }
        string preparedSource;
        if(document.VertexStage is { } generatedVertex)
        {
            string withRequirements = HlsxVertexSourceTransform.PrepareForBackend(document.Source, generatedVertex);
            HlsxBackendSource prepared = HlsxSourcePreparation.PrepareForFlatStorageBackend(withRequirements);
            preparedSource = HlsxVertexSourceTransform.InjectNativeSupport(prepared.Source, generatedVertex);
        }
        else
            preparedSource = HlsxSourcePreparation.PrepareGraphicsPipelineForFlatStorageBackend(document.Source, vertexEntryPoint, fragmentEntryPoint).Source;
        return EmitPreparedGraphicsPipeline(preparedSource, target, vertexEntryPoint, fragmentEntryPoint, context, document.VertexStage, null);
    }

    static HlsxGraphicsPipelineCompilationResult EmitPreparedGraphicsPipeline(string preparedSource, ShaderTarget target, string vertexEntryPoint, string fragmentEntryPoint, HlsxCompilationContext context, HlsxVertexDeclaration? generatedVertex, HlsxMeshPipelineLayout? mesh)
    {
        if(target == ShaderTarget.Dxbc && !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("DXBC emission requires the Windows D3DCompiler runtime.");
        SlangNativeGraphicsTarget nativeTarget = ShaderCompilation.ToNativeGraphicsTarget(target);
        SlangNativeRuntime runtime = SlangNativeRuntime.GetRequiredRuntime();
        SlangNativeGraphicsEmissionResult emitted = runtime.EmitGraphics(preparedSource, vertexEntryPoint, fragmentEntryPoint, SlangNativeSourceLanguage.Slang, nativeTarget, context.CaptureReflection && target != ShaderTarget.Spirv);
        context.NativeDiagnostics = emitted.Diagnostics;
        if(!emitted.Succeeded || emitted.VertexCode == null || emitted.FragmentCode == null)
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Slang, "COMPILATION_FAILED", "Native graphics compilation failed. See native diagnostics.");
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        }
        byte[] vertexCode = emitted.VertexCode;
        byte[] fragmentCode = emitted.FragmentCode;
        if(target == ShaderTarget.Dxbc)
        {
            vertexCode = ShaderCompilation.CompileDxbc(Encoding.UTF8.GetString(vertexCode), vertexEntryPoint, ShaderCompilation.GetHlslProfile(ShaderStage.Vertex));
            fragmentCode = ShaderCompilation.CompileDxbc(Encoding.UTF8.GetString(fragmentCode), fragmentEntryPoint, ShaderCompilation.GetHlslProfile(ShaderStage.Pixel));
        }
        if(context.CaptureReflection)
        {
            if(target == ShaderTarget.Spirv)
                context.Reflection = HlsxProgramReflection.FromGraphicsSpirv(vertexCode, fragmentCode);
            else
            {
                SlangProgramLayout layout = emitted.ProgramLayout ?? throw new InvalidOperationException("Slang returned no requested program layout.");
                context.Reflection = target is ShaderTarget.Dxbc or ShaderTarget.Dxil
                    ? HlsxProgramReflection.FromDirectX(target, layout, runtime.LibraryPath, (ShaderStage.Vertex, vertexCode), (ShaderStage.Pixel, fragmentCode))
                    : HlsxProgramReflection.FromDeclared(target, layout);
            }
        }
        if(target == ShaderTarget.Spirv && mesh != null)
            mesh = mesh.WithSpirvVertexBindings(vertexCode);
        return new(target, HlsxCompilationStatus.Success, new HlsxGraphicsPipeline(vertexEntryPoint, fragmentEntryPoint, vertexCode, fragmentCode, null, generatedVertex, mesh), context);
    }

    internal static HlsxDocument? AnalyzeGraphicsPipeline(string source, string vertexEntryPoint, string fragmentEntryPoint, HlsxCompilationContext context)
    {
        if(string.IsNullOrWhiteSpace(source))
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "EMPTY_SOURCE", "The shader source is empty.");
            return null;
        }
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        if(!ShaderCompilation.IsOrdinaryShader(document))
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "UNSUPPORTED_SHADER", "This pipeline compiles ordinary explicit graphics entries, not generated geometry, mesh or multipass declarations.");
            return null;
        }
        context.AddLanguageDiagnostics(document.Diagnostics.Where(diagnostic => diagnostic.Code != HlsxDiagnosticCodes.StandardLibraryStageUnavailable));
        context.AddLanguageDiagnostics(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, vertexEntryPoint, HlsxShaderStageMask.Vertex));
        context.AddLanguageDiagnostics(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, fragmentEntryPoint, HlsxShaderStageMask.Pixel));
        return context.HasErrors ? null : document;
    }
}
