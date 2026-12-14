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

/// <summary>Compiles HLSX source in memory without creating GPU resources or writing output files.</summary>
public static class HlsxCompiler
{
    /// <summary>Compiles a single-pass pixel shader to the selected target.</summary>
    public static HlsxCompilationResult Compile(string source, ShaderTarget target, string entryPoint = HlsxConventions.Shader.EntryPoint) => Compile(source, target, entryPoint, ShaderStage.Pixel);

    /// <summary>Compiles an explicitly selected entry point and stage.</summary>
    public static HlsxCompilationResult Compile(string source, ShaderTarget target, string entryPoint, ShaderStage stage) => Compile(source, target, entryPoint, stage, false);

    public static HlsxCompilationResult Compile(string source, ShaderTarget target, string entryPoint, ShaderStage stage, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        ValidateArguments(target, entryPoint, stage);
        HlsxCompilationContext context = new() { Stage = stage, CaptureReflection = captureReflection };
        if(string.IsNullOrWhiteSpace(source))
            return EmptySource(target, entryPoint, context);
        try { return ShaderCompilation.CompileDocument(HlsxDocumentAnalyzer.Analyze(source), target, entryPoint, context); }
        catch(Exception exception) when(IsToolFailure(exception)) { return ToolFailure(target, entryPoint, context, exception); }
    }

    /// <summary>Compiles an already lowered native entry. The host owns source preparation and capability validation.
    /// This path does not analyze HLSX declarations or inject runtime resources a second time.
    /// GLSL ES uses HlsxPreparedWebGlCompiler instead.</summary>
    public static HlsxCompilationResult CompilePrepared(string source, ShaderTarget target, string entryPoint, ShaderStage stage, bool captureReflection = false)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        ValidateArguments(target, entryPoint, stage);
        if(target == ShaderTarget.GlslEs)
            throw new ArgumentException("Prepared WebGL source requires the WebGL-specific emission path.", nameof(target));
        HlsxCompilationContext context = new() { Stage = stage, CaptureReflection = captureReflection };
        if(string.IsNullOrWhiteSpace(source))
            return EmptySource(target, entryPoint, context);
        try
        {
            byte[]? code = ShaderCompilation.EmitPrepared(source, target, entryPoint, context);
            return new(target, entryPoint, code != null ? HlsxCompilationStatus.Success : HlsxCompilationStatus.ShaderError, code, context);
        }
        catch(Exception exception) when(IsToolFailure(exception)) { return ToolFailure(target, entryPoint, context, exception); }
    }

    /// <summary>Reuses a previously analyzed document without performing source analysis twice.</summary>
    public static HlsxCompilationResult Compile(HlsxDocument document, ShaderTarget target, string entryPoint = HlsxConventions.Shader.EntryPoint) => Compile(document, target, entryPoint, ShaderStage.Pixel);

    /// <summary>Compiles an explicitly selected entry point and stage.</summary>
    public static HlsxCompilationResult Compile(HlsxDocument document, ShaderTarget target, string entryPoint, ShaderStage stage) => Compile(document, target, entryPoint, stage, false);

    public static HlsxCompilationResult Compile(HlsxDocument document, ShaderTarget target, string entryPoint, ShaderStage stage, bool captureReflection)
    {
        if(document is null)
            throw new ArgumentNullException(nameof(document));
        ValidateArguments(target, entryPoint, stage);
        HlsxCompilationContext context = new() { Stage = stage, CaptureReflection = captureReflection };
        if(string.IsNullOrWhiteSpace(document.Source))
            return EmptySource(target, entryPoint, context);
        try { return ShaderCompilation.CompileDocument(document, target, entryPoint, context); }
        catch(Exception exception) when(IsToolFailure(exception)) { return ToolFailure(target, entryPoint, context, exception); }
    }

    /// <summary>Compiles ordinary vertex and fragment entries together for WebGL 2. The caller owns GPU linking and resource creation.</summary>
    public static HlsxWebGlPipelineCompilationResult CompileWebGlPipeline(string source, string vertexEntryPoint, string fragmentEntryPoint) => CompileWebGlPipeline(source, vertexEntryPoint, fragmentEntryPoint, false);

    public static HlsxWebGlPipelineCompilationResult CompileWebGlPipeline(string source, string vertexEntryPoint, string fragmentEntryPoint, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        ValidateGraphicsEntries(vertexEntryPoint, fragmentEntryPoint);
        HlsxCompilationContext context = new() { Stage = ShaderStage.Pixel, CaptureReflection = captureReflection };
        try
        {
            HlsxDocument? document = GraphicsShaderCompilation.AnalyzeGraphicsPipeline(source, vertexEntryPoint, fragmentEntryPoint, context);
            if(document == null)
                return new(HlsxCompilationStatus.ShaderError, null, context);
            HlsxWebGlPipeline? pipeline = WebGlShaderCompilation.CompilePipeline(document, vertexEntryPoint, fragmentEntryPoint, context);
            return new(pipeline != null ? HlsxCompilationStatus.Success : HlsxCompilationStatus.ShaderError, pipeline, context);
        }
        catch(Exception exception) when(IsToolFailure(exception))
        {
            context.ToolError(exception);
            return new(HlsxCompilationStatus.ToolError, null, context);
        }
    }

    /// <summary>Compiles ordinary vertex and fragment entries in one Vulkan-targeted Slang program.</summary>
    public static HlsxSpirvPipelineCompilationResult CompileSpirvPipeline(string source, string vertexEntryPoint, string fragmentEntryPoint) => CompileSpirvPipeline(source, vertexEntryPoint, fragmentEntryPoint, false);

    public static HlsxSpirvPipelineCompilationResult CompileSpirvPipeline(string source, string vertexEntryPoint, string fragmentEntryPoint, bool captureReflection)
    {
        HlsxGraphicsPipelineCompilationResult result = CompileGraphicsPipeline(source, ShaderTarget.Spirv, vertexEntryPoint, fragmentEntryPoint, captureReflection);
        HlsxCompilationContext context = new() { Stage = ShaderStage.Pixel, NativeDiagnostics = result.NativeDiagnostics, Reflection = result.Reflection };
        context.Diagnostics.AddRange(result.Diagnostics);
        HlsxGraphicsPipeline? pipeline = result.Pipeline;
        return new(result.Status, pipeline == null ? null : new HlsxSpirvPipeline(vertexEntryPoint, fragmentEntryPoint, pipeline.VertexCode, pipeline.FragmentCode), context);
    }

    /// <summary>Compiles both ordinary graphics entries together for the selected target. Does not create a graphics API pipeline.</summary>
    public static HlsxGraphicsPipelineCompilationResult CompileGraphicsPipeline(string source, ShaderTarget target, string vertexEntryPoint, string fragmentEntryPoint) => CompileGraphicsPipeline(source, target, vertexEntryPoint, fragmentEntryPoint, false);

    public static HlsxGraphicsPipelineCompilationResult CompileGraphicsPipeline(string source, ShaderTarget target, string vertexEntryPoint, string fragmentEntryPoint, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        if(!Enum.IsDefined(typeof(ShaderTarget), target))
            throw new ArgumentOutOfRangeException(nameof(target));
        ValidateGraphicsEntries(vertexEntryPoint, fragmentEntryPoint);
        HlsxCompilationContext context = new() { Stage = ShaderStage.Pixel, CaptureReflection = captureReflection };
        try
        {
            HlsxDocument? document = GraphicsShaderCompilation.AnalyzeGraphicsPipeline(source, vertexEntryPoint, fragmentEntryPoint, context);
            if(document == null)
                return new(target, HlsxCompilationStatus.ShaderError, null, context);
            return GraphicsShaderCompilation.EmitGraphicsPipeline(document, target, vertexEntryPoint, fragmentEntryPoint, context);
        }
        catch(Exception exception) when(IsToolFailure(exception))
        {
            context.ToolError(exception);
            return new(target, HlsxCompilationStatus.ToolError, null, context);
        }
    }

    /// <summary>Compiles the declared generated vertex stage and conventional main pixel entry as a linked graphics program.</summary>
    public static HlsxGraphicsPipelineCompilationResult CompileGraphicsPipeline(string source, ShaderTarget target) => CompileGraphicsPipeline(source, target, false);

    public static HlsxGraphicsPipelineCompilationResult CompileGraphicsPipeline(string source, ShaderTarget target, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        if(!Enum.IsDefined(typeof(ShaderTarget), target))
            throw new ArgumentOutOfRangeException(nameof(target));
        HlsxCompilationContext context = new() { Stage = ShaderStage.Pixel, CaptureReflection = captureReflection };
        try { return GraphicsShaderCompilation.CompileGenerated(source, target, context); }
        catch(Exception exception) when(IsToolFailure(exception))
        {
            context.ToolError(exception);
            return new(target, HlsxCompilationStatus.ToolError, null, context);
        }
    }

    /// <summary>Compiles a supplied-mesh shader with host-declared transforms and optional instance data. The host owns buffers and physical vertex layouts.</summary>
    public static HlsxGraphicsPipelineCompilationResult CompileMeshPipeline(string source, ShaderTarget target, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances = null) => CompileMeshPipeline(source, target, transforms, instances, false);

    public static HlsxGraphicsPipelineCompilationResult CompileMeshPipeline(string source, ShaderTarget target, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        if(transforms is null)
            throw new ArgumentNullException(nameof(transforms));
        if(!Enum.IsDefined(typeof(ShaderTarget), target))
            throw new ArgumentOutOfRangeException(nameof(target));
        HlsxCompilationContext context = new() { Stage = ShaderStage.Pixel, CaptureReflection = captureReflection };
        try { return GraphicsShaderCompilation.CompileMesh(source, target, transforms, instances, context); }
        catch(Exception exception) when(IsToolFailure(exception))
        {
            context.ToolError(exception);
            return new(target, HlsxCompilationStatus.ToolError, null, context);
        }
    }

    /// <summary>Compiles the existing ordered multipass graph and final pixel entry. The host owns all render targets and execution.</summary>
    public static HlsxMultipassCompilationResult CompileMultipass(string source, ShaderTarget target) => CompileMultipass(source, target, false);

    public static HlsxMultipassCompilationResult CompileMultipass(string source, ShaderTarget target, bool captureReflection)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        if(!Enum.IsDefined(typeof(ShaderTarget), target))
            throw new ArgumentOutOfRangeException(nameof(target));
        HlsxCompilationContext context = new() { Stage = ShaderStage.Pixel, CaptureReflection = captureReflection };
        try { return MultipassShaderCompilation.Compile(source, target, context); }
        catch(Exception exception) when(IsToolFailure(exception))
        {
            context.ToolError(exception);
            return new(target, HlsxCompilationStatus.ToolError, null, context);
        }
    }

    static HlsxCompilationResult EmptySource(ShaderTarget target, string entryPoint, HlsxCompilationContext context)
    {
        context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "EMPTY_SOURCE", "The shader source is empty.");
        return new(target, entryPoint, HlsxCompilationStatus.ShaderError, null, context);
    }

    static HlsxCompilationResult ToolFailure(ShaderTarget target, string entryPoint, HlsxCompilationContext context, Exception exception)
    {
        context.ToolError(exception);
        return new(target, entryPoint, HlsxCompilationStatus.ToolError, null, context);
    }

    static void ValidateGraphicsEntries(string vertexEntryPoint, string fragmentEntryPoint)
    {
        if(vertexEntryPoint is null)
            throw new ArgumentNullException(nameof(vertexEntryPoint));
        if(string.IsNullOrWhiteSpace(vertexEntryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(vertexEntryPoint));
        if(fragmentEntryPoint is null)
            throw new ArgumentNullException(nameof(fragmentEntryPoint));
        if(string.IsNullOrWhiteSpace(fragmentEntryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(fragmentEntryPoint));
        if(vertexEntryPoint == fragmentEntryPoint)
            throw new ArgumentException("Vertex and fragment entries must be distinct.", nameof(fragmentEntryPoint));
    }

    static void ValidateArguments(ShaderTarget target, string entryPoint, ShaderStage stage)
    {
        if(!Enum.IsDefined(typeof(ShaderTarget), target))
            throw new ArgumentOutOfRangeException(nameof(target));
        if(!Enum.IsDefined(typeof(ShaderStage), stage))
            throw new ArgumentOutOfRangeException(nameof(stage));
        if(entryPoint is null)
            throw new ArgumentNullException(nameof(entryPoint));
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(entryPoint));
    }

    static bool IsToolFailure(Exception exception) => exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or FormatException or System.Security.SecurityException;
}
