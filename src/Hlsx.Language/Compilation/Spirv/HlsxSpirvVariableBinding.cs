namespace Hlsx.Language.Compilation.Spirv;

/// <summary>Native SPIR-V storage class values. Unknown values remain representable.</summary>
public enum HlsxSpirvStorageClass : uint
{
    UniformConstant = 0, Input = 1, Uniform = 2, Output = 3, Workgroup = 4,
    CrossWorkgroup = 5, Private = 6, Function = 7, Generic = 8, PushConstant = 9,
    AtomicCounter = 10, Image = 11, StorageBuffer = 12
}

/// <summary>A declared OpVariable and its explicit binding decorations, if any. Unlike the descriptor resource list,
/// this inventory retains undecorated and non-descriptor variables for host capability validation.</summary>
public sealed record HlsxSpirvVariableBinding(uint Id, string? Name, HlsxSpirvStorageClass StorageClass, uint? DescriptorSet, uint? Binding, HlsxSpirvResourceKind Kind, bool IsDescriptorArray);
