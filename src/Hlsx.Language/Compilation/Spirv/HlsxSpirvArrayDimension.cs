namespace Hlsx.Language.Compilation.Spirv;

/// <summary>A descriptor array dimension. Unknown or specialization-dependent lengths remain null.</summary>
public sealed record HlsxSpirvArrayDimension(ulong? Length, bool IsRuntimeSized);
