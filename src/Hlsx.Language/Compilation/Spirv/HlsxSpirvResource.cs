namespace Hlsx.Language.Compilation.Spirv;

/// <summary>A descriptor-decorated variable in one SPIR-V module, not an authored register or a cross-stage resource identity.</summary>
public sealed class HlsxSpirvResource
{
    public uint Id { get; }
    public string? Name { get; }
    public string? TypeName { get; }
    public uint? DescriptorSet { get; }
    public uint Binding { get; }
    public HlsxSpirvResourceKind Kind { get; }
    public bool IsDescriptorArray { get; }
    public IReadOnlyList<HlsxSpirvBufferMember> Members { get; }
    /// <summary>Recursive buffer layout when requested; null for non-buffer resources or basic reflection.</summary>
    public HlsxSpirvTypeLayout? BufferLayout { get; }
    /// <summary>Outer-to-inner descriptor array dimensions; null when layout reflection was not requested.</summary>
    public IReadOnlyList<HlsxSpirvArrayDimension>? DescriptorArrayDimensions { get; }

    /// <summary>Image type operands when detailed reflection was requested; null for non-image descriptors.</summary>
    public HlsxSpirvImageLayout? ImageLayout { get; internal init; }
    /// <summary>Explicit variable or underlying type decoration only; false is not proof of read/write usage.</summary>
    public bool NonReadable { get; internal init; }
    public bool NonWritable { get; internal init; }

    internal HlsxSpirvResource(uint id, string? name, string? typeName, uint? descriptorSet, uint binding, HlsxSpirvResourceKind kind, bool isDescriptorArray, IReadOnlyList<HlsxSpirvBufferMember> members, HlsxSpirvTypeLayout? bufferLayout, IReadOnlyList<HlsxSpirvArrayDimension>? descriptorArrayDimensions)
    {
        Id = id;
        Name = name;
        TypeName = typeName;
        DescriptorSet = descriptorSet;
        Binding = binding;
        Kind = kind;
        IsDescriptorArray = isDescriptorArray;
        Members = Array.AsReadOnly(members.ToArray());
        BufferLayout = bufferLayout;
        DescriptorArrayDimensions = descriptorArrayDimensions;
    }
}
