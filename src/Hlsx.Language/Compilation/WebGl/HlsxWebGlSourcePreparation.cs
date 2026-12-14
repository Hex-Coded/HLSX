using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Multipass;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Vertex;
using Hlsx.Language.Vertex.Backends.Hlsl;

namespace Hlsx.Language.Compilation.WebGl;

public static class HlsxWebGlSourcePreparation
{
    public static HlsxBackendSource PrepareBackend(string source, HlsxDocument document) => PrepareBackendCore(source, document, null);

    /// <summary>Prepares an ordinary WebGL fragment entry using its explicit entry point for stage validation.</summary>
    public static HlsxBackendSource PrepareBackend(string source, HlsxDocument document, string entryPoint)
    {
        if(string.IsNullOrWhiteSpace(entryPoint))
            throw new ArgumentException("An entry point is required.", nameof(entryPoint));
        return PrepareBackendCore(source, document, entryPoint);
    }

    static HlsxBackendSource PrepareBackendCore(string source, HlsxDocument document, string? entryPoint)
    {
        string passRewritten = HlsxMultipassSourceTransform.RewritePassTextureRegisters(source, document.PassGraph);
        string vertexPrepared = HlsxVertexSourceTransform.PrepareForBackend(passRewritten, document.VertexStage);
        return entryPoint == null ? HlsxSourcePreparation.PrepareForFlatStorageBackend(vertexPrepared, injectRuntimeCBuffers: false) : HlsxSourcePreparation.PrepareForFlatStorageBackend(vertexPrepared, false, entryPoint, HlsxShaderStageMask.Pixel);
    }

    public static string LowerForCompilation(string source, HlsxVertexDeclaration? vertexStage)
    {
        string lowered = HlsxWebGlCBufferInitializerLowering.RemoveUserInitializers(source);
        if(vertexStage is not null)
            lowered = HlsxHlslVertexSourceTransform.InjectNativeSupport(lowered, vertexStage, new HlsxVertexClipConvention(HlsxVertexClipDepthRange.NegativeOneToOne, HlsxVertexClipYAxis.Up));
        return lowered;
    }
}
