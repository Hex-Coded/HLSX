using System.Text.Json;
using System.Text.RegularExpressions;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation.WebGl;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Language.ShaderLanguage;
using Hlsx.SpirvCross;
using ShaderUI.Core.Compilation.Slang;
using System.Text;
using Hlsx.Language.Compilation;
using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;

namespace Hlsx.Compiler;

internal static class WebGlShaderCompilation
{
    const string ViewportHeightUniform = "hlslxViewportHeight";
    static readonly JsonSerializerOptions BundleOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    static readonly Regex UniformDeclaration = new(@"\buniform\s+(?:(?:lowp|mediump|highp)\s+)?(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*(?:(?<block>\{)|(?<variable>[A-Za-z_][A-Za-z0-9_]*)\s*(?<terminator>;)?)", RegexOptions.CultureInvariant);

    public static byte[]? Compile(HlsxDocument document, string entryPoint, HlsxCompilationContext context) => CompileFragment(document, entryPoint, context, false);

    internal static byte[]? CompileMultipassPass(HlsxDocument document, string entryPoint, HlsxCompilationContext context) => CompileFragment(document, entryPoint, context, true);

    static byte[]? CompileFragment(HlsxDocument document, string entryPoint, HlsxCompilationContext context, bool allowMultipass)
    {
        HlsxWebGlFragment? fragment = CompileCore(document, entryPoint, null, context, out _, allowMultipass);
        if(fragment == null)
            return null;
        byte[] code = JsonSerializer.SerializeToUtf8Bytes(fragment, BundleOptions);
        context.WebGl = fragment;
        return code;
    }

    public static HlsxWebGlPipeline? CompilePipeline(HlsxDocument document, string vertexEntryPoint, string fragmentEntryPoint, HlsxCompilationContext context)
    {
        HlsxWebGlFragment? fragment = CompileCore(document, fragmentEntryPoint, vertexEntryPoint, context, out string? vertexSource);
        return fragment == null ? null : new HlsxWebGlPipeline(vertexEntryPoint, fragmentEntryPoint, vertexSource!, fragment.FragmentSource, fragment.UniformBlocks, fragment.ViewportHeightUniform, fragment.SampledImages);
    }

    public static HlsxGraphicsPipeline? CompileMeshPipeline(HlsxDocument document, HlsxMeshDeclaration mesh, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances, HlsxCompilationContext context)
    {
        if(instances != null)
        {
            Unsupported(context, "WebGL instance buffers require verified nested uniform layouts.");
            return null;
        }
        HlsxBackendSource prepared = mesh.VertexEntryPoint is { } vertexEntry
            ? HlsxSourcePreparation.PrepareGraphicsPipelineForFlatStorageBackend(document.Source, vertexEntry, mesh.PixelEntryPoint, false)
            : HlsxSourcePreparation.PrepareForFlatStorageBackend(document.Source, false, mesh.PixelEntryPoint, HlsxShaderStageMask.Pixel);
        if(HasUnsupportedResources(document, prepared))
        {
            Unsupported(context, "WebGL meshes require registered media textures and samplers, flat numeric uniform buffers, and no text atlases or audio resources.");
            return null;
        }
        string injected = HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(prepared.Source, prepared.Usage);
        string loweredSource = HlsxWebGlSourcePreparation.LowerForCompilation(injected, null);
        HlsxMeshPreparedHlsl lowered = HlsxHlslMeshSourceTransform.PrepareForSpirv(loweredSource, mesh, transforms);
        HlsxWebGlFragment? fragment = CompilePrepared(document, lowered.Source, lowered.PixelEntryPoint, lowered.VertexEntryPoint, context, out string? vertexSource, out SlangNativeWebGlEmissionResult emitted);
        if(fragment == null)
            return null;
        try
        {
            HlsxMeshPipelineLayout logical = new(mesh, lowered.Requirements, lowered.VertexBindings, transforms, null);
            HlsxMeshPipelineLayout reflected = logical.WithSpirvVertexBindings(emitted.VertexSpirv!);
            var inputs = WebGlMeshReflection.ReadInputs(vertexSource!, reflected.SpirvVertexBindings!);
            var buffers = WebGlMeshReflection.ReadBuffers(vertexSource!, fragment.FragmentSource, emitted.VertexSpirv!, emitted.FragmentSpirv!, fragment.UniformBlocks);
            HlsxMeshPipelineLayout layout = new(mesh, lowered.Requirements, lowered.VertexBindings, transforms, null, webGlVertexBindings: inputs, webGlUniformLayouts: buffers);
            HlsxWebGlPipeline webGl = new(lowered.VertexEntryPoint, lowered.PixelEntryPoint, vertexSource!, fragment.FragmentSource, fragment.UniformBlocks, fragment.ViewportHeightUniform, fragment.SampledImages);
            return new HlsxGraphicsPipeline(lowered.VertexEntryPoint, lowered.PixelEntryPoint, Encoding.UTF8.GetBytes(webGl.VertexSource), Encoding.UTF8.GetBytes(webGl.FragmentSource), webGl, null, layout);
        }
        catch(InvalidOperationException exception)
        {
            Unsupported(context, exception.Message);
            return null;
        }
    }

    static bool HasUnsupportedResources(HlsxDocument document, HlsxBackendSource prepared, bool allowMultipass = false)
    {
        if((!allowMultipass && (document.Features.RequiresMultipassRuntime || document.PassGraph.Textures.Count != 0)) || document.Features.RequiresAudioRuntime || prepared.TextPlan is { RequiresTexture: true } || prepared.RequiresAudioRuntime || document.Resources.Any(resource => !resource.IsMediaFile) || document.Samplers.Any(sampler => sampler.IsComparisonSampler))
            return true;
        var textures = WebGlTextureInventory.Read(document);
        if(textures.Select(texture => texture.Name).Distinct(StringComparer.Ordinal).Count() != textures.Count || textures.Select(texture => texture.Slot).Distinct().Count() != textures.Count || document.Samplers.Select(sampler => sampler.Name).Distinct(StringComparer.Ordinal).Count() != document.Samplers.Count || document.Samplers.Select(sampler => sampler.Slot).Distinct().Count() != document.Samplers.Count)
            return true;
        // Remove only resources recognized by the media parser or pass graph.
        char[] remaining = HlsxSourceText.MaskNonCode(document.Source).ToCharArray();
        foreach(var resource in textures)
        {
            int start = resource.SourceOrder;
            if(start < 0 || start >= remaining.Length)
                return true;
            int end = Array.IndexOf(remaining, ';', start);
            if(end < start)
                return true;
            Array.Fill(remaining, ' ', start, end - start + 1);
        }
        return HlsxSourceText.ContainsTextureDeclaration(new string(remaining)) || (textures.Count == 0 && document.Samplers.Count != 0);
    }

    static HlsxWebGlFragment? CompileCore(HlsxDocument document, string entryPoint, string? vertexEntryPoint, HlsxCompilationContext context, out string? vertexSource, bool allowMultipass = false)
    {
        vertexSource = null;
        HlsxBackendSource prepared = document.VertexStage != null ? HlsxWebGlSourcePreparation.PrepareBackend(document.Source, document) : HlsxWebGlSourcePreparation.PrepareBackend(document.Source, document, entryPoint);
        if(HasUnsupportedResources(document, prepared, allowMultipass))
            return Unsupported(context, "GLSL ES requires registered media textures or declared pass textures in multipass programs, regular registered samplers, and no text atlases or audio resources.");

        string injected = HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(prepared.Source, prepared.Usage);
        string lowered = HlsxWebGlSourcePreparation.LowerForCompilation(injected, document.VertexStage);
        return CompilePrepared(document, lowered, entryPoint, vertexEntryPoint, context, out vertexSource, out _);
    }

    static HlsxWebGlFragment? CompilePrepared(HlsxDocument document, string lowered, string entryPoint, string? vertexEntryPoint, HlsxCompilationContext context, out string? vertexSource, out SlangNativeWebGlEmissionResult emitted)
    {
        vertexSource = null;
        emitted = HlsxPreparedWebGlCompiler.CompileSpirv(lowered, entryPoint, vertexEntryPoint);
        context.NativeDiagnostics = emitted.Diagnostics;
        if(!emitted.Succeeded || emitted.FragmentSpirv is not { Length: > 0 } || (vertexEntryPoint != null && emitted.VertexSpirv is not { Length: > 0 }))
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Slang, "COMPILATION_FAILED", "Native WebGL SPIR-V compilation failed. See native diagnostics.");
            return null;
        }

        SpirvToWebGlTranslation translated;
        try
        {
            translated = HlsxPreparedWebGlCompiler.TranslateSpirv(emitted.FragmentSpirv, emitted.VertexSpirv);
        }
        catch(InvalidOperationException exception)
        {
            context.Error(HlsxCompilerDiagnosticOrigin.SpirvCross, "TRANSLATION_FAILED", exception.Message);
            return null;
        }

        // A single artifact must not silently drop active resources. Match emitted
        // uniform declarations to the translator's actual binary-derived metadata.
        HashSet<string> emittedBlocks = new(StringComparer.Ordinal);
        bool requiresViewportHeight = false;
        foreach(Match match in UniformDeclaration.Matches(translated.FragmentSource + "\n" + (translated.VertexSource ?? "")))
        {
            string name = match.Groups["name"].Value;
            if(match.Groups["block"].Success)
                emittedBlocks.Add(name);
            else if(name == "float" && match.Groups["variable"].Value == ViewportHeightUniform && match.Groups["terminator"].Success)
                requiresViewportHeight = true;
            else if(name == "sampler2D" && match.Groups["variable"].Success && match.Groups["terminator"].Success) { }
            else
                return Unsupported(context, "The translated shader contains a uniform outside the supported WebGL bundle contract.");
        }
        if(!emittedBlocks.SetEquals(translated.UniformBlocks.Select(block => block.Name)))
            return Unsupported(context, "The translator could not resolve every emitted uniform block.");

        string? translatedVertex = translated.VertexSource;
        string translatedFragment = translated.FragmentSource;
        if(vertexEntryPoint != null)
        {
            if(!WebGlUniformBlockCompatibility.TryNormalize(translatedVertex!, translatedFragment, out string normalizedVertex, out string normalizedFragment, out string diagnostic))
                return Unsupported(context, diagnostic);
            translatedVertex = normalizedVertex;
            translatedFragment = normalizedFragment;
        }

        List<HlsxWebGlUniformBlock> uniformBlocks = [];
        HashSet<int> authoredRegisters = [];
        foreach(TranslatedUniformBlock block in translated.UniformBlocks)
        {
            if(block.SourceName is not string sourceName || !HlslCBufferReader.TryFindCBufferByName(lowered, sourceName, out HlslCBufferBody body) || body.RegisterIndex is not int register || !HlslCBufferReader.TryFindCBufferByRegister(lowered, register, out HlslCBufferBody registered) || registered.Name != sourceName || !authoredRegisters.Add(register))
                return Unsupported(context, $"Cannot resolve an unambiguous source register for uniform block '{block.Name}'.");
            uniformBlocks.Add(new(block.Name, sourceName, register, block.BindingPoint, Array.AsReadOnly(block.Members.ToArray())));
        }

        IReadOnlyList<HlsxWebGlSampledImage> sampledImages;
        try
        {
            sampledImages = WebGlSampledImageReflection.Read(document, translatedFragment, emitted.FragmentSpirv!, translatedVertex, emitted.VertexSpirv, translated);
        }
        catch(InvalidOperationException exception)
        {
            return Unsupported(context, exception.Message);
        }
        vertexSource = translatedVertex;
        HlsxWebGlFragment fragment = new(entryPoint, translatedFragment, uniformBlocks.AsReadOnly(), requiresViewportHeight ? ViewportHeightUniform : null, sampledImages);
        if(context.CaptureReflection)
            context.Reflection = HlsxProgramReflection.FromWebGl(emitted.FragmentSpirv!, emitted.VertexSpirv, fragment);
        return fragment;
    }

    static HlsxWebGlFragment? Unsupported(HlsxCompilationContext context, string message)
    {
        context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "UNSUPPORTED_WEBGL_BUNDLE", message);
        return null;
    }
}
