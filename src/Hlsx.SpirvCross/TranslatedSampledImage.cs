namespace Hlsx.SpirvCross;

/// <summary>A combined GLSL uniform and its original module-local SPIR-V descriptor IDs. A null sampler denotes SPIRV-Cross's synthetic sampler for image-only operations.</summary>
public sealed record TranslatedSampledImage(string Name, uint ImageId, uint? SamplerId)
{
    public string? ImageName { get; init; }
    public string? SamplerName { get; init; }
}
