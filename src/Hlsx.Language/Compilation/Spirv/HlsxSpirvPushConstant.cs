namespace Hlsx.Language.Compilation.Spirv;

/// <summary>Module-local push constant variable, independent of descriptor bindings.
/// Occupied bytes describe the decorated type, not a host pipeline push constant range or stage mask.</summary>
public sealed record HlsxSpirvPushConstant(uint Id, string? Name, string? TypeName, HlsxSpirvTypeLayout Layout);
