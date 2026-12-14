using Hlsx.Language.AutoParams;
using Hlsx.Language.StandardLibrary;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Text;

namespace Hlsx.Language.Compilation;

public static class HlsxSourcePreparation
{
    public static HlsxBackendSource PrepareForFlatStorageBackend(string? source) => PrepareForFlatStorageBackend(source, injectRuntimeCBuffers: true);

    public static HlsxBackendSource PrepareForFlatStorageBackend(string? source, bool injectRuntimeCBuffers) => PrepareCore(source, injectRuntimeCBuffers, null, HlsxShaderStageMask.None);

    /// <summary>Prepares a single ordinary entry point using its explicit stage for standard-library validation.</summary>
    public static HlsxBackendSource PrepareForFlatStorageBackend(string? source, bool injectRuntimeCBuffers, string entryPoint, HlsxShaderStageMask stage)
    {
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("An entry point is required.", nameof(entryPoint));
        return PrepareCore(source, injectRuntimeCBuffers, entryPoint, stage);
    }

    /// <summary>Prepares both ordinary graphics entries once using the flat-storage backend policy.</summary>
    public static HlsxBackendSource PrepareGraphicsPipelineForFlatStorageBackend(string? source, string vertexEntryPoint, string fragmentEntryPoint) => PrepareGraphicsPipelineForFlatStorageBackend(source, vertexEntryPoint, fragmentEntryPoint, true);

    /// <summary>Prepares linked entries while allowing a target to supply its own runtime buffer layout.</summary>
    public static HlsxBackendSource PrepareGraphicsPipelineForFlatStorageBackend(string? source, string vertexEntryPoint, string fragmentEntryPoint, bool injectRuntimeCBuffers)
    {
        if(string.IsNullOrWhiteSpace(vertexEntryPoint))
            throw new ArgumentException("An entry point is required.", nameof(vertexEntryPoint));
        if(string.IsNullOrWhiteSpace(fragmentEntryPoint))
            throw new ArgumentException("An entry point is required.", nameof(fragmentEntryPoint));
        return PrepareCore(source, injectRuntimeCBuffers, fragmentEntryPoint, HlsxShaderStageMask.Pixel, vertexEntryPoint);
    }

    static HlsxBackendSource PrepareCore(string? source, bool injectRuntimeCBuffers, string? entryPoint, HlsxShaderStageMask stage, string? vertexEntryPoint = null)
    {
        // Resolve authored engine values before injecting standard-library declarations.
        // Otherwise a public field such as Raymarch3DTraceResult.Position is rewritten to _Position.
        HlsxTextPlan text = HlsxTextPlan.Create(source);
        HlsxBackendSource backendSource = HlsxBackendSourceTransform.ForFlatStorageBackend(text.Source);
        string rewritten = vertexEntryPoint != null ? HlsxStandardLibraryTransform.RewriteGraphicsPipeline(backendSource.Source, vertexEntryPoint, entryPoint!) : entryPoint == null ? HlsxStandardLibraryTransform.Rewrite(backendSource.Source) : HlsxStandardLibraryTransform.Rewrite(backendSource.Source, entryPoint, stage);
        string finalSource = injectRuntimeCBuffers ? HlsxRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(rewritten, backendSource.Usage) : rewritten;
        return backendSource with { Source = HlsxTextHlsl.Inject(text, finalSource), TextPlan = text.RequiresTexture ? text : null };
    }
}
