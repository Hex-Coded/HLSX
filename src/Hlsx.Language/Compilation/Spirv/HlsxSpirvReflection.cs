using System.Buffers.Binary;
using System.Text;

namespace Hlsx.Language.Compilation.Spirv;

/// <summary>Reads descriptor decorations, entry point interfaces and optional recursive buffer layouts from little-endian SPIR-V. Does not validate the module or infer undecorated layouts.</summary>
public static class HlsxSpirvReflection
{
    const uint Magic = 0x07230203;
    const int HeaderWordCount = 5;
    const int WordSize = sizeof(uint);
    const int InstructionWordCountShift = 16;
    const uint OpcodeMask = 0xffff;
    const uint OpName = 5;
    const uint OpMemberName = 6;
    const uint OpEntryPoint = 15;
    const uint OpTypeBool = 20;
    const uint OpTypeInt = 21;
    const uint OpTypeFloat = 22;
    const uint OpTypeVector = 23;
    const uint OpTypeMatrix = 24;
    const uint OpTypeImage = 25;
    const uint OpTypeSampler = 26;
    const uint OpTypeSampledImage = 27;
    const uint OpTypeArray = 28;
    const uint OpTypeRuntimeArray = 29;
    const uint OpTypeStruct = 30;
    const uint OpTypePointer = 32;
    const uint OpConstant = 43;
    const uint OpVariable = 59;
    const uint OpDecorate = 71;
    const uint OpMemberDecorate = 72;
    const uint OpDecorationGroup = 73;
    const uint OpGroupDecorate = 74;
    const uint OpGroupMemberDecorate = 75;
    const uint UniformConstant = 0;
    const uint Input = 1;
    const uint Uniform = 2;
    const uint Output = 3;
    const uint PushConstant = 9;
    const uint StorageBuffer = 12;
    const uint Block = 2;
    const uint BufferBlock = 3;
    const uint RowMajor = 4;
    const uint ColMajor = 5;
    const uint ArrayStride = 6;
    const uint MatrixStride = 7;
    const uint BuiltIn = 11;
    const uint NonWritable = 24;
    const uint NonReadable = 25;
    const uint Location = 30;
    const uint Component = 31;
    const uint Index = 32;
    const uint Binding = 33;
    const uint DescriptorSet = 34;
    const uint Offset = 35;
    const uint DimBuffer = 5;
    const uint DimSubpassData = 6;
    const uint Sampled = 1;
    const uint Storage = 2;

    public static IReadOnlyList<HlsxSpirvResource> ReadResources(byte[] binary) => ReadCore(binary, false, false, true, false, out _, out _, out _, out _);

    /// <summary>Reads descriptors and recursively resolves recorded buffer types and literal array lengths. Occupied sizes exclude unspecified trailing padding.</summary>
    public static IReadOnlyList<HlsxSpirvResource> ReadResourceLayouts(byte[] binary) => ReadResourceLayouts(binary, out _);

    /// <summary>Reads resource layouts and counts module instructions in the same scan.</summary>
    public static IReadOnlyList<HlsxSpirvResource> ReadResourceLayouts(byte[] binary, out int instructionCount) => ReadCore(binary, true, false, true, false, out _, out _, out instructionCount, out _);

    /// <summary>Reads each entry point's declared input and output interface, including explicitly decorated locations and built-ins.</summary>
    public static IReadOnlyList<HlsxSpirvEntryPointInterface> ReadEntryPointInterfaces(byte[] binary)
    {
        ReadCore(binary, true, true, false, false, out IReadOnlyList<HlsxSpirvEntryPointInterface> interfaces, out _, out _, out _);
        return interfaces;
    }

    /// <summary>Reads descriptor layouts and declared stage interfaces in a single instruction scan.</summary>
    public static HlsxSpirvModuleReflection ReadModule(byte[] binary)
    {
        var resources = ReadCore(binary, true, true, true, false, out var interfaces, out var pushConstants, out int instructionCount, out _);
        return new(resources, interfaces) { PushConstants = pushConstants, InstructionCount = instructionCount };
    }

    /// <summary>Reads all declared variables and their explicit binding decorations without resolving recursive layouts.
    /// The host can reject unsupported storage classes and missing coordinates instead of silently dropping them.</summary>
    public static IReadOnlyList<HlsxSpirvVariableBinding> ReadVariableBindings(byte[] binary)
    {
        ReadCore(binary, false, false, false, true, out _, out _, out _, out var variables);
        return variables;
    }

    static IReadOnlyList<HlsxSpirvResource> ReadCore(byte[] binary, bool includeLayouts, bool includeInterfaces, bool includeResources, bool includeVariableBindings, out IReadOnlyList<HlsxSpirvEntryPointInterface> interfaces, out IReadOnlyList<HlsxSpirvPushConstant> pushConstants, out int instructionCount, out IReadOnlyList<HlsxSpirvVariableBinding> variableBindings)
    {
        if(binary == null)
            throw new ArgumentNullException(nameof(binary));
        if(binary.Length < HeaderWordCount * WordSize || binary.Length % WordSize != 0 || BinaryPrimitives.ReadUInt32LittleEndian(binary) != Magic)
            throw new InvalidOperationException("Expected a little-endian SPIR-V module.");

        Dictionary<uint, string> names = new();
        Dictionary<(uint Id, uint Member), string> memberNames = new();
        Dictionary<(uint Id, uint Decoration), uint> decorations = new();
        Dictionary<(uint Id, uint Member, uint Decoration), uint> memberDecorations = new();
        Dictionary<uint, (uint StorageClass, uint Type)> pointers = new();
        Dictionary<uint, (uint StorageClass, uint Pointer)> variables = new();
        Dictionary<uint, uint> arrays = new();
        Dictionary<uint, uint[]> structures = new();
        Dictionary<uint, HlsxSpirvResourceKind> resourceTypes = new();
        Dictionary<uint, (uint SampledType, uint Dimension, uint Depth, bool Arrayed, bool Multisampled, uint Sampled, uint Format, uint? Access)>? images = includeLayouts ? new() : null;
        Dictionary<uint, uint>? combinedImages = includeLayouts ? new() : null;
        List<(uint Model, uint Id, string Name, uint[] InterfaceIds)>? entryPoints = includeInterfaces ? new() : null;
        interfaces = Array.Empty<HlsxSpirvEntryPointInterface>();
        pushConstants = Array.Empty<HlsxSpirvPushConstant>();
        variableBindings = Array.Empty<HlsxSpirvVariableBinding>();
        HlsxSpirvLayoutReader? layoutReader = null;
        if(includeLayouts)
            layoutReader = new HlsxSpirvLayoutReader(type => Value(decorations, (type, ArrayStride)), ReadMembers);
        instructionCount = 0;
        int wordCount = binary.Length / WordSize;
        for(int position = HeaderWordCount; position < wordCount;)
        {
            uint instruction = ReadWord(binary, position);
            int count = (int)(instruction >> InstructionWordCountShift);
            if(count == 0 || count > wordCount - position)
                throw new InvalidOperationException("Invalid SPIR-V instruction length.");
            instructionCount++;
            uint opcode = instruction & OpcodeMask;
            uint Word(int index) => ReadWord(binary, position + index);
            switch(opcode)
            {
                case OpName when count >= 3:
                    names[Word(1)] = ReadName(binary, position + 2, count - 2);
                    break;
                case OpMemberName when count >= 4:
                    memberNames[(Word(1), Word(2))] = ReadName(binary, position + 3, count - 3);
                    break;
                case OpEntryPoint when includeInterfaces:
                {
                    if(count < 4)
                        throw new InvalidOperationException("Invalid SPIR-V entry point.");
                    string entryName = ReadName(binary, position + 3, count - 3, out int nameWords);
                    int firstInterface = 3 + nameWords;
                    uint[] ids = new uint[count - firstInterface];
                    for(int index = 0; index < ids.Length; index++)
                        ids[index] = Word(firstInterface + index);
                    entryPoints!.Add((Word(1), Word(2), entryName, ids));
                    break;
                }
                case OpTypePointer when count == 4:
                    pointers[Word(1)] = (Word(2), Word(3));
                    break;
                case OpVariable when count >= 4 && (includeInterfaces || includeVariableBindings || (Word(3) is UniformConstant or Uniform or StorageBuffer)):
                    variables[Word(2)] = (Word(3), Word(1));
                    break;
                case OpTypeBool when count == 2:
                    layoutReader?.AddScalar(Word(1), HlsxSpirvTypeKind.Boolean, null);
                    break;
                case OpTypeInt when count == 4:
                    layoutReader?.AddScalar(Word(1), Word(3) == 0 ? HlsxSpirvTypeKind.UnsignedInteger : HlsxSpirvTypeKind.SignedInteger, Word(2));
                    break;
                case OpTypeFloat when count == 3:
                    layoutReader?.AddScalar(Word(1), HlsxSpirvTypeKind.FloatingPoint, Word(2));
                    break;
                case OpTypeVector when count == 4:
                    layoutReader?.AddComposite(Word(1), HlsxSpirvTypeKind.Vector, Word(2), Word(3));
                    break;
                case OpTypeMatrix when count == 4:
                    layoutReader?.AddComposite(Word(1), HlsxSpirvTypeKind.Matrix, Word(2), Word(3));
                    break;
                case OpTypeArray when count == 4:
                    arrays[Word(1)] = Word(2);
                    layoutReader?.AddComposite(Word(1), HlsxSpirvTypeKind.Array, Word(2), Word(3));
                    break;
                case OpTypeRuntimeArray when count == 3:
                    arrays[Word(1)] = Word(2);
                    layoutReader?.AddComposite(Word(1), HlsxSpirvTypeKind.RuntimeArray, Word(2), null);
                    break;
                case OpConstant when count is 4 or 5:
                    layoutReader?.AddConstant(Word(2), Word(1), Word(3), count == 5 ? Word(4) : null);
                    break;
                case OpTypeStruct when count >= 2:
                    uint[] members = new uint[count - 2];
                    for(int index = 0; index < members.Length; index++)
                        members[index] = Word(index + 2);
                    structures[Word(1)] = members;
                    layoutReader?.AddStructure(Word(1));
                    break;
                case OpTypeImage when count >= 9:
                    resourceTypes[Word(1)] = ImageKind(Word(3), Word(7));
                    if(images != null)
                        images[Word(1)] = (Word(2), Word(3), Word(4), Word(5) != 0, Word(6) != 0, Word(7), Word(8), count >= 10 ? Word(9) : null);
                    break;
                case OpTypeSampler when count == 2:
                    resourceTypes[Word(1)] = HlsxSpirvResourceKind.Sampler;
                    break;
                case OpTypeSampledImage when count == 3:
                    resourceTypes[Word(1)] = HlsxSpirvResourceKind.CombinedImageSampler;
                    if(combinedImages != null)
                        combinedImages[Word(1)] = Word(2);
                    break;
                case OpDecorate when count >= 3:
                    uint decoration = Word(2);
                    if(decoration is Block or BufferBlock || (includeLayouts && (decoration is NonWritable or NonReadable)))
                        AddDecoration(decorations, (Word(1), decoration), 0);
                    else if((decoration is Binding or DescriptorSet or ArrayStride) || (includeInterfaces && IsInterfaceDecoration(decoration)))
                    {
                        if(count != 4)
                            throw new InvalidOperationException("Invalid SPIR-V descriptor, array or interface decoration.");
                        AddDecoration(decorations, (Word(1), decoration), Word(3));
                    }
                    break;
                case OpMemberDecorate when count >= 4:
                    uint memberDecoration = Word(3);
                    if(memberDecoration is RowMajor or ColMajor || (includeLayouts && (memberDecoration is NonReadable or NonWritable)))
                    {
                        if(count != 4)
                            throw new InvalidOperationException("Invalid SPIR-V member flag decoration.");
                        AddDecoration(memberDecorations, (Word(1), Word(2), memberDecoration), 0);
                    }
                    else if((memberDecoration is Offset or MatrixStride) || (includeInterfaces && IsInterfaceDecoration(memberDecoration)))
                    {
                        if(count != 5)
                            throw new InvalidOperationException("Invalid SPIR-V member layout or interface decoration.");
                        AddDecoration(memberDecorations, (Word(1), Word(2), memberDecoration), Word(4));
                    }
                    break;
                case OpDecorationGroup:
                case OpGroupDecorate:
                case OpGroupMemberDecorate:
                    throw new NotSupportedException("SPIR-V reflection currently requires direct decorations, not decoration groups.");
            }
            position += count;
        }

        if(includeInterfaces)
            interfaces = ReadInterfaces();
        if(includeVariableBindings)
        {
            List<HlsxSpirvVariableBinding> result = new(variables.Count);
            foreach(var variable in variables)
            {
                uint id = variable.Key;
                var (storageClass, pointer) = variable.Value;
                HlsxSpirvResourceKind kind = HlsxSpirvResourceKind.Unknown;
                bool isArray = false;
                if(storageClass is UniformConstant or Uniform or StorageBuffer)
                    kind = ResolveResourceType(storageClass, pointer, out _, out isArray);
                result.Add(new(id, Name(names, id), (HlsxSpirvStorageClass)storageClass, Value(decorations, (id, DescriptorSet)), Value(decorations, (id, Binding)), kind, isArray));
            }
            variableBindings = Array.AsReadOnly(result.ToArray());
        }
        if(!includeResources)
            return Array.Empty<HlsxSpirvResource>();

        List<HlsxSpirvResource> resources = new();
        List<HlsxSpirvPushConstant>? constants = includeInterfaces && includeLayouts ? new() : null;
        foreach(var variable in variables.OrderBy(pair => pair.Key))
        {
            uint id = variable.Key;
            var (storageClass, pointer) = variable.Value;
            if(storageClass == PushConstant && constants != null)
            {
                if(!pointers.TryGetValue(pointer, out var blockPointer) || blockPointer.StorageClass != PushConstant || !structures.ContainsKey(blockPointer.Type) || !decorations.ContainsKey((blockPointer.Type, Block)))
                    throw new InvalidOperationException("SPIR-V push constant has no valid decorated block type.");
                constants.Add(new(id, Name(names, id), Name(names, blockPointer.Type), layoutReader!.ReadType(blockPointer.Type)));
                continue;
            }
            if(storageClass is not (UniformConstant or Uniform or StorageBuffer) || !decorations.TryGetValue((id, Binding), out uint binding))
                continue;
            HlsxSpirvResourceKind kind = ResolveResourceType(storageClass, pointer, out uint type, out bool isArray);
            var pointee = pointers[pointer];

            HlsxSpirvTypeLayout? bufferLayout = null;
            IReadOnlyList<HlsxSpirvBufferMember> reflectedMembers = Array.Empty<HlsxSpirvBufferMember>();
            if(kind is HlsxSpirvResourceKind.UniformBuffer or HlsxSpirvResourceKind.StorageBuffer)
            {
                if(!structures.ContainsKey(type))
                    throw new InvalidOperationException("SPIR-V buffer block has no structure type.");
                bufferLayout = layoutReader?.ReadType(type);
                reflectedMembers = bufferLayout?.Members ?? ReadMembers(type);
            }
            HlsxSpirvImageLayout? imageLayout = null;
            uint imageType = combinedImages != null && combinedImages.TryGetValue(type, out uint underlyingImage) ? underlyingImage : type;
            if(images != null && images.TryGetValue(imageType, out var image))
                imageLayout = new(layoutReader!.ReadType(image.SampledType), image.Dimension, image.Depth, image.Arrayed, image.Multisampled, image.Sampled, image.Format, image.Access);
            resources.Add(new HlsxSpirvResource(id, Name(names, id), Name(names, type), Value(decorations, (id, DescriptorSet)), binding, kind, isArray, reflectedMembers, bufferLayout, layoutReader?.ReadArrayDimensions(pointee.Type))
            {
                ImageLayout = imageLayout,
                NonReadable = decorations.ContainsKey((id, NonReadable)) || decorations.ContainsKey((type, NonReadable)),
                NonWritable = decorations.ContainsKey((id, NonWritable)) || decorations.ContainsKey((type, NonWritable))
            });
        }
        if(constants != null)
            pushConstants = Array.AsReadOnly(constants.ToArray());
        return Array.AsReadOnly(resources.ToArray());

        HlsxSpirvResourceKind ResolveResourceType(uint storageClass, uint pointer, out uint type, out bool isArray)
        {
            if(!pointers.TryGetValue(pointer, out var pointee) || pointee.StorageClass != storageClass)
                throw new InvalidOperationException("SPIR-V descriptor has an invalid pointer type.");
            type = pointee.Type;
            isArray = arrays.ContainsKey(type);
            if(isArray)
            {
                HashSet<uint> visited = new();
                while(arrays.TryGetValue(type, out uint element))
                {
                    if(!visited.Add(type))
                        throw new InvalidOperationException("Cyclic SPIR-V descriptor array type.");
                    type = element;
                }
            }
            HlsxSpirvResourceKind kind = HlsxSpirvResourceKind.Unknown;
            if(storageClass == Uniform && decorations.ContainsKey((type, Block)))
                kind = HlsxSpirvResourceKind.UniformBuffer;
            else if((storageClass == StorageBuffer && decorations.ContainsKey((type, Block))) || (storageClass == Uniform && decorations.ContainsKey((type, BufferBlock))))
                kind = HlsxSpirvResourceKind.StorageBuffer;
            else if(storageClass == UniformConstant && resourceTypes.TryGetValue(type, out HlsxSpirvResourceKind resourceKind))
                kind = resourceKind;

            return kind;
        }

        IReadOnlyList<HlsxSpirvEntryPointInterface> ReadInterfaces()
        {
            List<HlsxSpirvEntryPointInterface> result = new();
            Dictionary<uint, IReadOnlyList<HlsxSpirvInterfaceElement>> interfaceMembers = new();
            foreach(var entry in entryPoints!)
            {
                List<HlsxSpirvInterfaceVariable> inputs = new();
                List<HlsxSpirvInterfaceVariable> outputs = new();
                HashSet<uint> seen = new();
                foreach(uint id in entry.InterfaceIds)
                {
                    if(!seen.Add(id))
                        throw new InvalidOperationException("Duplicate SPIR-V entry point interface ID.");
                    if(!variables.TryGetValue(id, out var variable))
                        throw new InvalidOperationException("SPIR-V entry point references an unknown variable.");
                    // SPIR-V 1.4 and later may also list non-I/O globals here.
                    if(variable.StorageClass is not (Input or Output))
                        continue;
                    if(!pointers.TryGetValue(variable.Pointer, out var pointee) || pointee.StorageClass != variable.StorageClass)
                        throw new InvalidOperationException("SPIR-V interface has an invalid pointer type.");
                    HlsxSpirvTypeLayout interfaceType = layoutReader!.ReadType(pointee.Type);
                    HlsxSpirvInterfaceElement element = new(Name(names, id), interfaceType, Value(decorations, (id, Location)), Value(decorations, (id, Component)), Value(decorations, (id, Index)), Value(decorations, (id, BuiltIn)), ReadInterfaceMembers(interfaceType));
                    (variable.StorageClass == Input ? inputs : outputs).Add(new HlsxSpirvInterfaceVariable(id, element));
                }
                result.Add(new HlsxSpirvEntryPointInterface(entry.Id, entry.Name, entry.Model, Array.AsReadOnly(inputs.ToArray()), Array.AsReadOnly(outputs.ToArray())));
            }
            return Array.AsReadOnly(result.ToArray());

            IReadOnlyList<HlsxSpirvInterfaceElement> ReadInterfaceMembers(HlsxSpirvTypeLayout type)
            {
                // Interface blocks may be wrapped in arrays (e.g. per-vertex inputs).
                // Preserve the array shape on TypeLayout; member locations are not expanded.
                while(type.Kind is HlsxSpirvTypeKind.Array or HlsxSpirvTypeKind.RuntimeArray)
                    type = type.ElementType!;
                if(type.Kind != HlsxSpirvTypeKind.Structure)
                    return Array.Empty<HlsxSpirvInterfaceElement>();
                if(interfaceMembers.TryGetValue(type.TypeId, out IReadOnlyList<HlsxSpirvInterfaceElement>? cached))
                    return cached;
                List<HlsxSpirvInterfaceElement> members = new(type.Members.Count);
                foreach(HlsxSpirvBufferMember member in type.Members)
                {
                    HlsxSpirvTypeLayout memberType = member.TypeLayout!;
                    uint? Decoration(uint decoration) => Value(memberDecorations, (type.TypeId, member.Index, decoration));
                    members.Add(new HlsxSpirvInterfaceElement(member.Name, memberType, Decoration(Location), Decoration(Component), Decoration(Index), Decoration(BuiltIn), ReadInterfaceMembers(memberType)));
                }
                IReadOnlyList<HlsxSpirvInterfaceElement> reflected = Array.AsReadOnly(members.ToArray());
                interfaceMembers.Add(type.TypeId, reflected);
                return reflected;
            }
        }

        IReadOnlyList<HlsxSpirvBufferMember> ReadMembers(uint structure)
        {
            if(!structures.TryGetValue(structure, out uint[]? memberTypes))
                throw new InvalidOperationException("SPIR-V buffer block has no structure type.");
            List<HlsxSpirvBufferMember> members = new(memberTypes.Length);
            for(uint member = 0; member < memberTypes.Length; member++)
            {
                bool row = memberDecorations.ContainsKey((structure, member, RowMajor));
                bool column = memberDecorations.ContainsKey((structure, member, ColMajor));
                if(row && column)
                    throw new InvalidOperationException("Conflicting SPIR-V matrix major decorations.");
                HlsxSpirvMatrixMajor? major = row ? HlsxSpirvMatrixMajor.Row : column ? HlsxSpirvMatrixMajor.Column : null;
                uint? matrixStride = Value(memberDecorations, (structure, member, MatrixStride));
                uint memberType = memberTypes[member];
                members.Add(new HlsxSpirvBufferMember(member, Name(memberNames, (structure, member)), Value(memberDecorations, (structure, member, Offset)), matrixStride, major, Value(decorations, (memberType, ArrayStride)))
                {
                    TypeLayout = layoutReader?.ReadType(memberType, matrixStride, major),
                    NonReadable = memberDecorations.ContainsKey((structure, member, NonReadable)),
                    NonWritable = memberDecorations.ContainsKey((structure, member, NonWritable))
                });
            }
            return members;
        }
    }

    static bool IsInterfaceDecoration(uint decoration) => decoration is Location or Component or Index or BuiltIn;

    static HlsxSpirvResourceKind ImageKind(uint dimension, uint sampled)
    {
        if(dimension == DimSubpassData)
            return HlsxSpirvResourceKind.InputAttachment;
        if(dimension == DimBuffer)
            return sampled == Sampled ? HlsxSpirvResourceKind.UniformTexelBuffer : sampled == Storage ? HlsxSpirvResourceKind.StorageTexelBuffer : HlsxSpirvResourceKind.Unknown;
        return sampled == Sampled ? HlsxSpirvResourceKind.SampledImage : sampled == Storage ? HlsxSpirvResourceKind.StorageImage : HlsxSpirvResourceKind.Unknown;
    }

    static void AddDecoration<X>(Dictionary<X, uint> decorations, X key, uint value) where X : notnull
    {
        if(decorations.TryGetValue(key, out uint previous) && previous != value)
            throw new InvalidOperationException("Conflicting SPIR-V decorations.");
        decorations[key] = value;
    }

    static uint? Value<X>(Dictionary<X, uint> decorations, X key) where X : notnull => decorations.TryGetValue(key, out uint value) ? value : null;

    static string? Name<X>(Dictionary<X, string> names, X key) where X : notnull => names.TryGetValue(key, out string? name) ? name : null;

    static string ReadName(byte[] binary, int position, int count) => ReadName(binary, position, count, out _);

    static string ReadName(byte[] binary, int position, int count, out int consumedWords)
    {
        ReadOnlySpan<byte> encoded = binary.AsSpan(position * WordSize, count * WordSize);
        int terminator = encoded.IndexOf((byte)0);
        if(terminator < 0)
            throw new InvalidOperationException("Invalid SPIR-V name.");
        consumedWords = terminator / WordSize + 1;
        return Encoding.UTF8.GetString(encoded[..terminator]);
    }

    static uint ReadWord(byte[] binary, int position) => BinaryPrimitives.ReadUInt32LittleEndian(binary.AsSpan(position * WordSize, WordSize));
}
