namespace Hlsx.Language.Compilation.Spirv;

// Resolves the type graph collected by the shared instruction reader. A matrix's
// physical layout belongs to its containing member, not to its mathematical type.
internal sealed class HlsxSpirvLayoutReader
{
    // Bound recursion even for hostile or malformed type graphs. Normal shader layouts are much shallower.
    const int MaxTypeDepth = 64;
    const int BitsPerByte = 8;
    const int WordBits = 32;
    const int WideWordBits = 64;

    readonly Func<uint, uint?> readArrayStride;
    readonly Func<uint, IReadOnlyList<HlsxSpirvBufferMember>> readMembers;
    readonly Dictionary<uint, (HlsxSpirvTypeKind Kind, uint? Operand, uint? Count)> types = new();
    readonly Dictionary<uint, (uint Type, uint Low, uint? High)> constants = new();
    readonly Dictionary<(uint Type, uint? MatrixStride, HlsxSpirvMatrixMajor? Major), HlsxSpirvTypeLayout> resolved = new();
    readonly HashSet<uint> active = new();

    internal HlsxSpirvLayoutReader(Func<uint, uint?> readArrayStride, Func<uint, IReadOnlyList<HlsxSpirvBufferMember>> readMembers)
    {
        this.readArrayStride = readArrayStride;
        this.readMembers = readMembers;
    }

    internal void AddScalar(uint id, HlsxSpirvTypeKind kind, uint? width) => types[id] = (kind, width, null);
    internal void AddComposite(uint id, HlsxSpirvTypeKind kind, uint element, uint? count) => types[id] = (kind, element, count);
    internal void AddStructure(uint id) => types[id] = (HlsxSpirvTypeKind.Structure, null, null);
    internal void AddConstant(uint id, uint type, uint low, uint? high) => constants[id] = (type, low, high);

    internal IReadOnlyList<HlsxSpirvArrayDimension> ReadArrayDimensions(uint id)
    {
        List<HlsxSpirvArrayDimension> dimensions = new();
        // The descriptor reader has already checked this array chain for cycles.
        while(types.TryGetValue(id, out var definition) && definition.Kind is HlsxSpirvTypeKind.Array or HlsxSpirvTypeKind.RuntimeArray)
        {
            dimensions.Add(new HlsxSpirvArrayDimension(LiteralLength(definition.Count), definition.Kind == HlsxSpirvTypeKind.RuntimeArray));
            id = definition.Operand!.Value;
        }
        return Array.AsReadOnly(dimensions.ToArray());
    }

    internal HlsxSpirvTypeLayout ReadType(uint id, uint? matrixStride = null, HlsxSpirvMatrixMajor? major = null)
    {
        var key = (id, matrixStride, major);
        if(resolved.TryGetValue(key, out HlsxSpirvTypeLayout? existing))
            return existing;
        if(active.Count >= MaxTypeDepth)
            throw new NotSupportedException("SPIR-V buffer layout nesting exceeds the supported depth.");
        if(!active.Add(id))
            throw new InvalidOperationException("Cyclic SPIR-V buffer layout type.");
        try
        {
            HlsxSpirvTypeLayout result = ResolveType(id, matrixStride, major);
            resolved.Add(key, result);
            return result;
        }
        finally
        {
            active.Remove(id);
        }
    }

    HlsxSpirvTypeLayout ResolveType(uint id, uint? matrixStride, HlsxSpirvMatrixMajor? major)
    {
        if(!types.TryGetValue(id, out var definition))
            return new HlsxSpirvTypeLayout(id, HlsxSpirvTypeKind.Unknown);
        var (kind, operand, count) = definition;
        switch(kind)
        {
            case HlsxSpirvTypeKind.Boolean:
                // SPIR-V logical booleans do not specify a physical byte size.
                return new HlsxSpirvTypeLayout(id, kind);
            case HlsxSpirvTypeKind.SignedInteger:
            case HlsxSpirvTypeKind.UnsignedInteger:
            case HlsxSpirvTypeKind.FloatingPoint:
                return new HlsxSpirvTypeLayout(id, kind, bitWidth: operand, occupiedByteCount: ScalarSize(operand));
            case HlsxSpirvTypeKind.Vector:
            {
                HlsxSpirvTypeLayout element = ReadType(operand!.Value);
                return new HlsxSpirvTypeLayout(id, kind, elementType: element, elementCount: count, occupiedByteCount: Product(element.OccupiedByteCount, count));
            }
            case HlsxSpirvTypeKind.Matrix:
            {
                HlsxSpirvTypeLayout column = ReadType(operand!.Value);
                ulong? majorCount = major == HlsxSpirvMatrixMajor.Row ? column.ElementCount : major == HlsxSpirvMatrixMajor.Column ? count : null;
                ulong? vectorSize = major == HlsxSpirvMatrixMajor.Row ? Product(column.ElementType?.OccupiedByteCount, count) : major == HlsxSpirvMatrixMajor.Column ? column.OccupiedByteCount : null;
                return new HlsxSpirvTypeLayout(id, kind, elementType: column, elementCount: count, stride: matrixStride, matrixMajor: major, occupiedByteCount: StridedSize(majorCount, matrixStride, vectorSize));
            }
            case HlsxSpirvTypeKind.Array:
            case HlsxSpirvTypeKind.RuntimeArray:
            {
                HlsxSpirvTypeLayout element = ReadType(operand!.Value, matrixStride, major);
                ulong? length = LiteralLength(count);
                uint? stride = readArrayStride(id);
                return new HlsxSpirvTypeLayout(id, kind, elementType: element, elementCount: length, stride: stride, occupiedByteCount: StridedSize(length, stride, element.OccupiedByteCount));
            }
            case HlsxSpirvTypeKind.Structure:
            {
                IReadOnlyList<HlsxSpirvBufferMember> members = readMembers(id);
                ulong? size = StructureSize(members);
                return new HlsxSpirvTypeLayout(id, kind, members: members, occupiedByteCount: size);
            }
            default:
                return new HlsxSpirvTypeLayout(id, HlsxSpirvTypeKind.Unknown);
        }
    }

    ulong? LiteralLength(uint? id)
    {
        if(!id.HasValue || !constants.TryGetValue(id.Value, out var constant) || !types.TryGetValue(constant.Type, out var definition))
            return null;
        if(definition.Kind is not (HlsxSpirvTypeKind.SignedInteger or HlsxSpirvTypeKind.UnsignedInteger) || definition.Operand is not (8 or 16 or 32 or 64))
            return null;
        int width = (int)definition.Operand.Value;
        if((width == WideWordBits) != constant.High.HasValue)
            return null;
        ulong value = ((ulong)(constant.High ?? 0) << WordBits) | constant.Low;
        if(width < WideWordBits)
            value &= (1UL << width) - 1;
        if(value == 0 || (definition.Kind == HlsxSpirvTypeKind.SignedInteger && (value & (1UL << (width - 1))) != 0))
            return null;
        return value;
    }

    static ulong? ScalarSize(uint? width) => width is 8 or 16 or 32 or 64 ? width.Value / BitsPerByte : null;

    static ulong? Product(ulong? left, ulong? right) => left.HasValue && right.HasValue ? checked(left.Value * right.Value) : null;

    static ulong? StridedSize(ulong? count, uint? stride, ulong? elementSize)
    {
        if(!count.HasValue || count.Value == 0 || !stride.HasValue || stride.Value == 0 || !elementSize.HasValue || stride.Value < elementSize.Value)
            return null;
        return checked((count.Value - 1) * stride.Value + elementSize.Value);
    }

    static ulong? StructureSize(IReadOnlyList<HlsxSpirvBufferMember> members)
    {
        ulong size = 0;
        foreach(HlsxSpirvBufferMember member in members)
        {
            if(!member.Offset.HasValue || member.TypeLayout?.OccupiedByteCount is not ulong memberSize)
                return null;
            size = Math.Max(size, checked(member.Offset.Value + memberSize));
        }
        return size;
    }
}
