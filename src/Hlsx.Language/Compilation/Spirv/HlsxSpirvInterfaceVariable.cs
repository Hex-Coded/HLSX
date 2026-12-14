namespace Hlsx.Language.Compilation.Spirv;

/// <summary>An input or output variable listed by an entry point. The variable ID is module-local.</summary>
public sealed record HlsxSpirvInterfaceVariable(uint Id, HlsxSpirvInterfaceElement Element);
