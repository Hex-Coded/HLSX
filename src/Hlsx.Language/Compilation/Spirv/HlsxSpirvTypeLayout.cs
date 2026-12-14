namespace Hlsx.Language.Compilation.Spirv;

/// <summary>A module-local type and its explicit storage layout. The occupied byte count ends after the last occupied byte, excluding unspecified trailing padding.</summary>
public sealed class HlsxSpirvTypeLayout
{
    public uint TypeId { get; }
    public HlsxSpirvTypeKind Kind { get; }
    public uint? BitWidth { get; }
    /// <summary>Component type for vectors, column-vector type for matrices, and element type for arrays.</summary>
    public HlsxSpirvTypeLayout? ElementType { get; }
    /// <summary>Vector component count, mathematical matrix column count, or literal array length.</summary>
    public ulong? ElementCount { get; }
    /// <summary>Array stride or physical matrix major-vector stride, in bytes.</summary>
    public uint? Stride { get; }
    public HlsxSpirvMatrixMajor? MatrixMajor { get; }
    public IReadOnlyList<HlsxSpirvBufferMember> Members { get; }
    /// <summary>Null when a required decoration, type size or array length is unknown. Not a padded allocation size.</summary>
    public ulong? OccupiedByteCount { get; }

    internal HlsxSpirvTypeLayout(uint typeId, HlsxSpirvTypeKind kind, uint? bitWidth = null, HlsxSpirvTypeLayout? elementType = null, ulong? elementCount = null, uint? stride = null, HlsxSpirvMatrixMajor? matrixMajor = null, IReadOnlyList<HlsxSpirvBufferMember>? members = null, ulong? occupiedByteCount = null)
    {
        TypeId = typeId;
        Kind = kind;
        BitWidth = bitWidth;
        ElementType = elementType;
        ElementCount = elementCount;
        Stride = stride;
        MatrixMajor = matrixMajor;
        Members = members == null ? Array.Empty<HlsxSpirvBufferMember>() : Array.AsReadOnly(members.ToArray());
        OccupiedByteCount = occupiedByteCount;
    }
}
