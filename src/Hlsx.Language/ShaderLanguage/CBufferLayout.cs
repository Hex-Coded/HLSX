using System.Text;
using Hlsx.Language.Collections;

namespace Hlsx.Language.ShaderLanguage;

public enum CBufferScalarKind
{
    Float,
    UInt,
    Float2,
    Float3,
    Float4
}

public readonly struct CBufferField
{
    public string Name { get; }
    public string ShaderPath { get; }
    public string StructName { get; }
    public string HlslName { get; }
    public CBufferScalarKind Kind { get; }
    public int ArrayLength { get; }
    public bool IsArray => ArrayLength > 1;
    CBufferField(string name, string shaderPath, CBufferScalarKind kind, int arrayLength = 1)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        ShaderPath = string.IsNullOrWhiteSpace(shaderPath) ? Name : shaderPath;
        Kind = kind;
        ArrayLength = Math.Max(1, arrayLength);
        int dot = ShaderPath.IndexOf('.');
        if(dot < 0)
        {
            StructName = "";
            HlslName = ShaderPath;
            return;
        }
        if(IsArray)
            throw new NotSupportedException("Cbuffer arrays must use flat storage names.");
        if(dot == 0 || dot == ShaderPath.Length - 1 || ShaderPath.IndexOf('.', dot + 1) >= 0)
            throw new NotSupportedException($"Only one-level cbuffer shader paths are supported. Invalid path: '{ShaderPath}'.");
        StructName = ShaderPath[..dot];
        HlslName = ShaderPath[(dot + 1)..];
    }
    public int ElementSize => Kind switch
    {
        CBufferScalarKind.Float => 4,
        CBufferScalarKind.UInt => 4,
        CBufferScalarKind.Float2 => 8,
        CBufferScalarKind.Float3 => 12,
        CBufferScalarKind.Float4 => 16,
        _ => 4
    };
    public int Size => IsArray ? Align16(ElementSize) * ArrayLength : ElementSize;
    public string HlslType => Kind switch
    {
        CBufferScalarKind.Float => "float",
        CBufferScalarKind.UInt => "uint",
        CBufferScalarKind.Float2 => "float2",
        CBufferScalarKind.Float3 => "float3",
        CBufferScalarKind.Float4 => "float4",
        _ => "float"
    };
    public string DeclarationName => IsArray ? HlslName + "[" + ArrayLength + "]" : HlslName;
    public static CBufferField F(string name) => new(name, name, CBufferScalarKind.Float);
    public static CBufferField U(string name) => new(name, name, CBufferScalarKind.UInt);
    public static CBufferField F2(string name) => new(name, name, CBufferScalarKind.Float2);
    public static CBufferField F3(string name) => new(name, name, CBufferScalarKind.Float3);
    public static CBufferField F4(string name) => new(name, name, CBufferScalarKind.Float4);
    public static CBufferField F4Array(string name, int count) => new(name, name, CBufferScalarKind.Float4, count);
    public static CBufferField F(string name, string shaderPath) => new(name, shaderPath, CBufferScalarKind.Float);
    public static CBufferField U(string name, string shaderPath) => new(name, shaderPath, CBufferScalarKind.UInt);
    public static CBufferField F2(string name, string shaderPath) => new(name, shaderPath, CBufferScalarKind.Float2);
    public static CBufferField F3(string name, string shaderPath) => new(name, shaderPath, CBufferScalarKind.Float3);
    public static CBufferField F4(string name, string shaderPath) => new(name, shaderPath, CBufferScalarKind.Float4);
    static int Align16(int value) => (value + 15) & ~15;
}

public sealed class CBufferLayout
{
    public readonly struct Placed
    {
        public string Name { get; init; }
        public string ShaderPath { get; init; }
        public string StructName { get; init; }
        public string HlslName { get; init; }
        public string HlslType { get; init; }
        public int Offset { get; init; }
        public int Size { get; init; }
        public int ArrayLength { get; init; }
        public bool IsArray => ArrayLength > 1;
        public bool IsPad { get; init; }
        public string DeclarationName => IsArray ? HlslName + "[" + ArrayLength + "]" : HlslName;
    }
    readonly IReadOnlyList<Placed> placed;
    readonly Dictionary<string, int> offsetByName;
    readonly Dictionary<int, string> nameByOffset;
    readonly HashSet<int> namedOffsets;
    public int SizeInBytes { get; }
    public IReadOnlyList<Placed> PlacedFields => placed;
    CBufferLayout(List<Placed> placed, Dictionary<string, int> offsetByName, Dictionary<int, string> nameByOffset, HashSet<int> namedOffsets, int sizeInBytes)
    {
        this.placed = HlsxCollectionSnapshot.Freeze(placed);
        this.offsetByName = offsetByName;
        this.nameByOffset = nameByOffset;
        this.namedOffsets = namedOffsets;
        SizeInBytes = sizeInBytes;
    }
    public static CBufferLayout Build(params CBufferField[] fields)
    {
        List<Placed> placed = [];
        Dictionary<string, int> offsetByName = new(StringComparer.Ordinal);
        Dictionary<int, string> nameByOffset = [];
        HashSet<int> namedOffsets = [];
        HashSet<string> closedStructs = new(StringComparer.Ordinal);
        int offset = 0;
        string currentStruct = "";
        foreach(CBufferField field in fields ?? [])
        {
            string nextStruct = field.StructName;
            if(!string.Equals(currentStruct, nextStruct, StringComparison.Ordinal))
            {
                if(!string.IsNullOrEmpty(currentStruct))
                {
                    int bumped = Align16(offset);
                    EmitPad(placed, offset, bumped - offset, currentStruct);
                    offset = bumped;
                    _ = closedStructs.Add(currentStruct);
                }
                if(!string.IsNullOrEmpty(nextStruct))
                {
                    if(closedStructs.Contains(nextStruct))
                        throw new InvalidOperationException($"CBuffer struct '{nextStruct}' fields must be contiguous.");
                    int bumped = Align16(offset);
                    EmitPad(placed, offset, bumped - offset, "");
                    offset = bumped;
                }
                currentStruct = nextStruct;
            }
            if(field.IsArray)
            {
                if(!string.IsNullOrEmpty(currentStruct))
                    throw new InvalidOperationException($"Cbuffer array '{field.Name}' cannot be a struct member.");
                int bumped = Align16(offset);
                EmitPad(placed, offset, bumped - offset, "");
                offset = bumped;
            }
            int size = field.Size;
            if(!field.IsArray && size > 4 && (offset % 16) + size > 16)
            {
                int bumped = Align16(offset);
                EmitPad(placed, offset, bumped - offset, currentStruct);
                offset = bumped;
            }
            if(!offsetByName.TryAdd(field.Name, offset))
                throw new InvalidOperationException($"Duplicate cbuffer field name '{field.Name}'.");
            if(!string.Equals(field.Name, field.ShaderPath, StringComparison.Ordinal))
                offsetByName[field.ShaderPath] = offset;
            nameByOffset[offset] = field.Name;
            _ = namedOffsets.Add(offset);
            placed.Add(new Placed { Name = field.Name, ShaderPath = field.ShaderPath, StructName = field.StructName, HlslName = field.HlslName, HlslType = field.HlslType, Offset = offset, Size = size, ArrayLength = field.ArrayLength, IsPad = false });
            offset += size;
        }
        if(!string.IsNullOrEmpty(currentStruct))
        {
            int bumped = Align16(offset);
            EmitPad(placed, offset, bumped - offset, currentStruct);
            offset = bumped;
        }
        int finalSize = Align16(offset);
        EmitPad(placed, offset, finalSize - offset, "");
        return new CBufferLayout(placed, offsetByName, nameByOffset, namedOffsets, finalSize);
    }
    static void EmitPad(List<Placed> placed, int offset, int bytes, string structName)
    {
        int remaining = bytes;
        int current = offset;
        while(remaining > 0)
        {
            int size = remaining >= 16 ? 16 : remaining >= 12 ? 12 : remaining >= 8 ? 8 : 4;
            string type = size switch { 16 => "float4", 12 => "float3", 8 => "float2", _ => "float" };
            placed.Add(new Placed { Name = "", ShaderPath = "", StructName = structName, HlslName = "", HlslType = type, Offset = current, Size = size, ArrayLength = 1, IsPad = true });
            current += size;
            remaining -= size;
        }
    }
    public int OffsetOf(string name)
    {
        if(TryOffsetOf(name, out int offset))
            return offset;
        throw new KeyNotFoundException("Unknown cbuffer field '" + name + "'.");
    }
    public bool TryOffsetOf(string name, out int offset)
    {
        offset = 0;
        return !string.IsNullOrWhiteSpace(name) && offsetByName.TryGetValue(name, out offset);
    }
    public string ToHlsl(string cbufferName, int register, string padPrefix)
    {
        StringBuilder sb = new();
        AppendStructs(sb, padPrefix);
        _ = sb.Append("cbuffer ").Append(cbufferName).Append(" : register(b").Append(register).AppendLine(")");
        _ = sb.AppendLine("{");
        int padCounter = 0;
        HashSet<string> emittedStructs = new(StringComparer.Ordinal);
        for(int i = 0; i < placed.Count; i++)
        {
            Placed p = placed[i];
            if(!string.IsNullOrEmpty(p.StructName))
            {
                if(emittedStructs.Add(p.StructName))
                    _ = sb.Append("    ").Append(StructTypeName(p.StructName)).Append(' ').Append(p.StructName).AppendLine(";");
                while(i + 1 < placed.Count && string.Equals(placed[i + 1].StructName, p.StructName, StringComparison.Ordinal))
                    i++;
                continue;
            }
            string name = p.IsPad ? padPrefix + padCounter++ : p.DeclarationName;
            _ = sb.Append("    ").Append(p.HlslType).Append(' ').Append(name).AppendLine(";");
        }
        _ = sb.AppendLine("};");
        return sb.ToString();
    }
    void AppendStructs(StringBuilder sb, string padPrefix)
    {
        string[] structNames = placed.Where(static p => !string.IsNullOrEmpty(p.StructName)).Select(static p => p.StructName).Distinct(StringComparer.Ordinal).ToArray();
        for(int n = 0; n < structNames.Length; n++)
        {
            string structName = structNames[n];
            _ = sb.Append("struct ").AppendLine(StructTypeName(structName));
            _ = sb.AppendLine("{");
            int padCounter = 0;
            for(int i = 0; i < placed.Count; i++)
            {
                Placed p = placed[i];
                if(!string.Equals(p.StructName, structName, StringComparison.Ordinal))
                    continue;
                string name = p.IsPad ? padPrefix + "_" + structName + "_pad" + padCounter++ : p.DeclarationName;
                _ = sb.Append("    ").Append(p.HlslType).Append(' ').Append(name).AppendLine(";");
            }
            _ = sb.AppendLine("};");
            _ = sb.AppendLine();
        }
    }
    static string StructTypeName(string structName)
    {
        if(string.Equals(structName, "metrics", StringComparison.Ordinal))
            return "ShaderUIMetrics";
        return string.IsNullOrWhiteSpace(structName) ? "ShaderUIStruct" : "ShaderUI" + char.ToUpperInvariant(structName[0]) + structName[1..];
    }
    public string ToSparseHlsl(string cbufferName, int register, IEnumerable<string> fieldNames)
    {
        if(string.IsNullOrWhiteSpace(cbufferName))
            throw new ArgumentException("Cbuffer name cannot be empty.", nameof(cbufferName));
        if(fieldNames == null)
            throw new ArgumentNullException(nameof(fieldNames));
        HashSet<string> requested = new(StringComparer.Ordinal);
        foreach(string fieldName in fieldNames)
            if(!string.IsNullOrWhiteSpace(fieldName))
                _ = requested.Add(fieldName);
        if(requested.Count == 0)
            return "";
        if(requested.Contains("_cpuVirtualCoreCount") && offsetByName.ContainsKey("_cpuCoreUsage"))
            _ = requested.Add("_cpuCoreUsage");
        if(requested.Contains("_ramSlotCount") && offsetByName.ContainsKey("_ramSlotCapacity"))
            _ = requested.Add("_ramSlotCapacity");
        List<Placed> selected = [];
        for(int i = 0; i < placed.Count; i++)
        {
            Placed field = placed[i];
            if(field.IsPad || !requested.Remove(field.Name))
                continue;
            if(field.Name.IndexOf('.') >= 0)
                throw new InvalidOperationException($"Cbuffer storage field '{field.Name}' is not flat. Public dotted paths must be rewritten to flat storage names before physical cbuffer generation.");
            ValidatePackOffset(field);
            selected.Add(field);
        }
        if(requested.Count > 0)
            throw new KeyNotFoundException("Cbuffer fields were requested but are not present in the canonical layout: " + string.Join(", ", requested.OrderBy(static value => value, StringComparer.Ordinal)) + ".");
        StringBuilder sb = new();
        _ = sb.Append("cbuffer ").Append(cbufferName).Append(" : register(b").Append(register).AppendLine(")");
        _ = sb.AppendLine("{");
        for(int i = 0; i < selected.Count; i++)
        {
            Placed field = selected[i];
            _ = sb.Append("    ").Append(field.HlslType).Append(' ').Append(field.DeclarationName).Append(" : packoffset(").Append(FormatPackOffset(field.Offset, field.IsArray)).AppendLine(");");
        }
        _ = sb.AppendLine("};");
        return sb.ToString();
    }
    public string PackOffsetOf(string name) => FormatPackOffset(OffsetOf(name), wholeRegister: false);
    static void ValidatePackOffset(Placed field)
    {
        if(field.Offset < 0 || (field.Offset & 3) != 0)
            throw new InvalidOperationException($"Cbuffer field '{field.Name}' has invalid byte offset {field.Offset}.");
        if(field.IsArray)
        {
            if((field.Offset & 15) != 0)
                throw new InvalidOperationException($"Cbuffer array '{field.Name}' must begin on a 16-byte register boundary.");
            return;
        }
        int firstComponent = (field.Offset & 15) / 4;
        int componentCount = (field.Size + 3) / 4;
        if(firstComponent + componentCount > 4)
            throw new InvalidOperationException($"Cbuffer field '{field.Name}' at offset {field.Offset} crosses a 16-byte register boundary.");
    }
    static string FormatPackOffset(int byteOffset, bool wholeRegister)
    {
        if(byteOffset < 0 || (byteOffset & 3) != 0)
            throw new ArgumentOutOfRangeException(nameof(byteOffset), byteOffset, "Packoffset byte offsets must be non-negative and four-byte aligned.");
        int register = byteOffset / 16;
        if(wholeRegister)
            return "c" + register;
        int component = (byteOffset & 15) / 4;
        return "c" + register + "." + "xyzw"[component];
    }
    public void AssertCoverage(params int[] writtenOffsets)
    {
        HashSet<int> written = [.. writtenOffsets];
        foreach(int expected in namedOffsets)
            if(!written.Contains(expected))
                throw new InvalidOperationException($"cbuffer coverage error: field '{NameAtOffset(expected)}' (offset {expected}) is declared but never written.");
        foreach(int got in written)
            if(!namedOffsets.Contains(got))
                throw new InvalidOperationException($"cbuffer coverage error: offset {got} is written but is not a named field (stale OFF_ constant?).");
    }
    public void AssertSize(int expectedSize)
    {
        if(SizeInBytes != expectedSize)
            throw new InvalidOperationException($"cbuffer size mismatch: computed {SizeInBytes}, expected {expectedSize}.");
    }
    string NameAtOffset(int offset) => nameByOffset.TryGetValue(offset, out string? name) ? name : "?";
    static int Align16(int value) => (value + 15) & ~15;
}
