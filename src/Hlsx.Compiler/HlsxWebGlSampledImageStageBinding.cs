namespace Hlsx.Compiler;

/// <summary>Module-local SPIR-V descriptor coordinates for a translated sampler uniform.</summary>
public sealed record HlsxWebGlSampledImageStageBinding(ShaderStage Stage, uint TextureDescriptorSet, uint TextureBinding, uint? SamplerDescriptorSet, uint? SamplerBinding);
