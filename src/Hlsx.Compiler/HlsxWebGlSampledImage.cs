using Hlsx.Language.Materials;

namespace Hlsx.Compiler;

/// <summary>A GLSL ES sampler2D uniform and its authored resource identities. GL texture units are assigned by the host after linking.</summary>
public sealed record HlsxWebGlSampledImage(string Name, string TextureName, int TextureRegister, string? SamplerName, int? SamplerRegister, HlsxSamplerSettings? SamplerSettings, IReadOnlyList<HlsxWebGlSampledImageStageBinding> StageBindings);
