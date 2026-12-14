namespace Hlsx.Language.Compilation.Spirv;

/// <summary>Decorations of a block or nested structure member. Offsets are relative to the containing structure.</summary>
public sealed record HlsxSpirvBufferMember(uint Index, string? Name, uint? Offset, uint? MatrixStride, HlsxSpirvMatrixMajor? MatrixMajor, uint? ArrayStride)
{
    /// <summary>Resolved type tree when requested through ReadResourceLayouts; otherwise null.</summary>
    public HlsxSpirvTypeLayout? TypeLayout { get; internal init; }
    /// <summary>Explicit member decorations, not proof of actual usage.</summary>
    public bool NonReadable { get; internal init; }
    public bool NonWritable { get; internal init; }
}
