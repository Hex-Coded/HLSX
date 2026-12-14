namespace Hlsx.Compiler;

public sealed class HlsxWebGlFragment
{
    public string Format => "hlsx-webgl-fragment";
    public int Version => 1;
    public string Target => "glsl-es";
    public string SourceEntryPoint { get; }
    public string EntryPoint => "main";
    public string FragmentSource { get; }
    public IReadOnlyList<HlsxWebGlUniformBlock> UniformBlocks { get; }
    public string? ViewportHeightUniform { get; }
    public IReadOnlyList<HlsxWebGlSampledImage> SampledImages { get; }

    internal HlsxWebGlFragment(string sourceEntryPoint, string fragmentSource, IReadOnlyList<HlsxWebGlUniformBlock> uniformBlocks, string? viewportHeightUniform, IReadOnlyList<HlsxWebGlSampledImage> sampledImages)
    {
        SourceEntryPoint = sourceEntryPoint;
        FragmentSource = fragmentSource;
        UniformBlocks = uniformBlocks;
        ViewportHeightUniform = viewportHeightUniform;
        SampledImages = sampledImages;
    }
}
