namespace Hlsx.Slang;

// The numeric categories are the pinned Slang ABI, not interchangeable API binding classes.
public enum SlangLayoutCategory : uint
{
    None = 0, Mixed = 1, ConstantBuffer = 2, ShaderResource = 3, UnorderedAccess = 4,
    VaryingInput = 5, VaryingOutput = 6, Sampler = 7, Uniform = 8, DescriptorTableSlot = 9,
    SpecializationConstant = 10, PushConstantBuffer = 11, RegisterSpace = 12,
    Generic = 13, RayPayload = 14, HitAttributes = 15, CallablePayload = 16, ShaderRecord = 17,
    ExistentialTypeParameter = 18, ExistentialObjectParameter = 19, SubElementRegisterSpace = 20, InputAttachmentIndex = 21, MetalArgumentBufferElement = 22,
    MetalAttribute = 23, MetalPayload = 24
}

public enum SlangLayoutTypeKind : uint
{
    None = 0, Struct = 1, Array = 2, Matrix = 3, Vector = 4, Scalar = 5,
    ConstantBuffer = 6, Resource = 7, Sampler = 8, TextureBuffer = 9, StorageBuffer = 10,
    ParameterBlock = 11, GenericTypeParameter = 12, Interface = 13, OutputStream = 14,
    MeshOutput = 15, Specialized = 16, Feedback = 17, Pointer = 18, DynamicResource = 19, Enum = 20
}

/// <summary>Units depend on Category. Uniform offsets and sizes are bytes; other categories are not byte measures.
/// Unknown native measures remain null. Nested coordinates are relative to their containing layout.</summary>
public sealed record SlangLayoutCoordinate(SlangLayoutCategory Category, ulong? Offset, ulong? Space, ulong? Size);

public sealed record SlangVariableLayout(string? Name, string? Semantic, ulong? SemanticIndex, IReadOnlyList<SlangLayoutCoordinate> Coordinates, SlangTypeLayout Type);

/// <summary>Declared linked-program type layout, not post-optimization resource usage. Numeric scalar, shape,
/// access and matrix mode values are native Slang enumerants. Null denotes unavailable or inapplicable data.</summary>
public sealed record SlangTypeLayout(SlangLayoutTypeKind Kind, string? Name, uint? ScalarType,
    uint? Rows, uint? Columns, ulong? ElementCount, bool IsUnboundedArray, ulong? UniformSize,
    ulong? UniformStride, ulong? ArrayElementStride, uint? MatrixLayoutMode,
    uint? ResourceShape, uint? ResourceAccess, SlangTypeLayout? ElementType,
    IReadOnlyList<SlangVariableLayout> Fields);

public sealed record SlangEntryPointLayout(string? Name, string? NameOverride, uint Stage, IReadOnlyList<SlangVariableLayout> Parameters, SlangVariableLayout? Result);

/// <summary>Managed snapshot of the linked program; no native pointers escape the compilation session.</summary>
public sealed record SlangProgramLayout(IReadOnlyList<SlangVariableLayout> Globals, SlangVariableLayout? GlobalScope, IReadOnlyList<SlangEntryPointLayout> EntryPoints);

public enum SlangNativeShaderStage { Pixel, Vertex, Compute }
