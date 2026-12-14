namespace Hlsx.Slang;

/// <summary>Native D3D_SHADER_INPUT_TYPE values. This is the binding class in the compiled shader, not source-level access analysis.</summary>
public enum DirectXResourceKind : uint
{
    ConstantBuffer = 0, TextureBuffer = 1, Texture = 2, Sampler = 3,
    TypedUnorderedAccess = 4, StructuredBuffer = 5, RWStructuredBuffer = 6,
    ByteAddressBuffer = 7, RWByteAddressBuffer = 8, AppendStructuredBuffer = 9,
    ConsumeStructuredBuffer = 10, RWStructuredBufferWithCounter = 11,
    AccelerationStructure = 12, FeedbackTexture = 13
}

public sealed record DirectXResourceBinding(string? Name, DirectXResourceKind Kind, uint Register, uint Count, uint? RegisterSpace, uint? RangeId, uint Flags, uint ReturnType, uint Dimension, uint SampleCount);

/// <summary>Native D3D_SHADER_VARIABLE_CLASS. Matrix orientation is reported, not inferred.</summary>
public enum DirectXVariableClass : uint
{
    Scalar = 0, Vector = 1, MatrixRows = 2, MatrixColumns = 3, Object = 4, Struct = 5,
    InterfaceClass = 6, InterfacePointer = 7
}

/// <summary>Offsets of members are relative to their containing type. Elements is zero for non-arrays.
/// D3D reflection does not expose general array or matrix stride; do not derive these from size.</summary>
public sealed record DirectXTypeLayout(string? Name, DirectXVariableClass Class, uint ScalarType, uint Rows, uint Columns, uint Elements, uint Offset, IReadOnlyList<DirectXTypeMember> Members);

public sealed record DirectXTypeMember(string? Name, DirectXTypeLayout Type);

/// <summary>Flags include the native used-variable flag. Size is the bytecode reflection variable size.</summary>
public sealed record DirectXVariableLayout(string? Name, uint Offset, uint Size, uint Flags, DirectXTypeLayout Type)
{
    const uint UsedFlag = 2;
    public bool IsUsed => (Flags & UsedFlag) != 0;

    /// <summary>Embedded native default bytes, copied while reflection is alive. Empty when absent or not requested.</summary>
    public ReadOnlyMemory<byte> DefaultValue { get; init; }
}

public sealed record DirectXBufferLayout(string? Name, uint Kind, uint Size, uint Flags, IReadOnlyList<DirectXVariableLayout> Variables);

/// <summary>Native signature masks are retained verbatim; output read/write masks differ in meaning from input masks.</summary>
public sealed record DirectXSignatureParameter(string? Semantic, uint SemanticIndex, uint Register, uint SystemValue, uint ComponentType, byte Mask, byte ReadWriteMask, uint Stream, uint MinimumPrecision);

/// <summary>Managed snapshot of reflection obtained from emitted DirectX bytecode. No native objects are retained.</summary>
public sealed record DirectXShaderReflection(uint ShaderVersion, IReadOnlyList<DirectXResourceBinding> Resources, IReadOnlyList<DirectXBufferLayout> Buffers, IReadOnlyList<DirectXSignatureParameter> Inputs, IReadOnlyList<DirectXSignatureParameter> Outputs)
{
    /// <summary>Instruction count reported by the native shader reflection descriptor.</summary>
    public uint InstructionCount { get; init; }
}

/// <summary>Native resource and buffer reflection without reading stage signatures.</summary>
public sealed record DirectXResourceReflection(uint InstructionCount, IReadOnlyList<DirectXResourceBinding> Resources, IReadOnlyList<DirectXBufferLayout> Buffers);
