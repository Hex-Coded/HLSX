namespace Hlsx.Compiler;

/// <summary>Paired GLSL ES 3.00 stages translated from one linked Slang program.</summary>
public sealed class HlsxWebGlPipeline
{
    public string VertexEntryPoint { get; }
    public string FragmentEntryPoint { get; }
    public string VertexSource { get; }
    public string FragmentSource { get; }
    public IReadOnlyList<HlsxWebGlUniformBlock> UniformBlocks { get; }
    public string? ViewportHeightUniform { get; }
    public IReadOnlyList<HlsxWebGlSampledImage> SampledImages { get; }

    internal HlsxWebGlPipeline(string vertexEntryPoint, string fragmentEntryPoint, string vertexSource, string fragmentSource, IReadOnlyList<HlsxWebGlUniformBlock> uniformBlocks, string? viewportHeightUniform, IReadOnlyList<HlsxWebGlSampledImage> sampledImages)
    {
        VertexEntryPoint = vertexEntryPoint;
        FragmentEntryPoint = fragmentEntryPoint;
        VertexSource = vertexSource;
        FragmentSource = fragmentSource;
        UniformBlocks = uniformBlocks;
        ViewportHeightUniform = viewportHeightUniform;
        SampledImages = sampledImages;
    }
}
