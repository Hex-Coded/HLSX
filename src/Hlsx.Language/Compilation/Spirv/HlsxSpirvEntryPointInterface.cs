namespace Hlsx.Language.Compilation.Spirv;

/// <summary>The declared interface of one SPIR-V entry point, not a resource liveness analysis. ExecutionModel is the numeric SPIR-V execution model enumerant.</summary>
public sealed record HlsxSpirvEntryPointInterface(uint Id, string Name, uint ExecutionModel, IReadOnlyList<HlsxSpirvInterfaceVariable> Inputs, IReadOnlyList<HlsxSpirvInterfaceVariable> Outputs);
