namespace Hlsx.SpirvCross;

public sealed record SpirvToWebGlTranslation(string FragmentSource, IReadOnlyList<TranslatedUniformBlock> UniformBlocks)
{
    public string? VertexSource { get; init; }
    public IReadOnlyList<TranslatedSampledImage> FragmentSampledImages { get; init; } = Array.Empty<TranslatedSampledImage>();
    public IReadOnlyList<TranslatedSampledImage> VertexSampledImages { get; init; } = Array.Empty<TranslatedSampledImage>();
}
