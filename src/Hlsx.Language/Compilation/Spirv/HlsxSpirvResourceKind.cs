namespace Hlsx.Language.Compilation.Spirv;

public enum HlsxSpirvResourceKind
{
    Unknown,
    UniformBuffer,
    StorageBuffer,
    SampledImage,
    StorageImage,
    Sampler,
    CombinedImageSampler,
    UniformTexelBuffer,
    StorageTexelBuffer,
    InputAttachment
}
