namespace Hlsx.Language.Compilation.Spirv;

/// <summary>Literal OpTypeImage operands. Dimension, depth, sampled and format preserve SPIR-V enumerants.
/// AccessQualifier is present only when the optional operand was emitted.</summary>
public sealed record HlsxSpirvImageLayout(HlsxSpirvTypeLayout SampledType, uint Dimension, uint Depth,
    bool Arrayed, bool Multisampled, uint Sampled, uint Format, uint? AccessQualifier);
