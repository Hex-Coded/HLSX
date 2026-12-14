using System.Text.RegularExpressions;
using Hlsx.Language.Compilation.Spirv;

namespace Hlsx.Compiler;

// Verify only the flat, numeric std140 subset. Reject rather than infer an ABI
// for declarations outside that subset. SPIR-V layout alone is not a GL layout.
internal static class WebGlMeshReflection
{
    const ulong ScalarBytes = 4;
    const ulong Std140Alignment = 16;
    static readonly Regex VertexInput = new(@"^\s*(?:layout\s*\((?<layout>[^)]*)\)\s*)?in\s+(?:(?:lowp|mediump|highp)\s+)?(?<type>\w+)\s+(?<name>\w+)(?<extra>[^;]*);", RegexOptions.Multiline | RegexOptions.CultureInvariant);
    static readonly Regex Location = new(@"^\s*location\s*=\s*(?<value>\d+)\s*$", RegexOptions.CultureInvariant);
    static readonly Regex Block = new(@"layout\s*\((?<layout>[^)]*)\)\s*uniform\s+(?:(?:lowp|mediump|highp)\s+)?(?<name>\w+)\s*\{(?<body>[^}]*)\}\s*(?:\w+\s*)?;", RegexOptions.CultureInvariant);
    static readonly Regex Member = new(@"\A\s*(?:layout\s*\(\s*(?<major>row_major|column_major)\s*\)\s*)?(?:(?:lowp|mediump|highp)\s+)?(?<type>\w+)\s+(?<name>\w+)\s*\z", RegexOptions.CultureInvariant);
    static readonly Regex DefaultMajor = new(@"layout\s*\(\s*(?<major>row_major|column_major)\s*\)\s*uniform\s*;", RegexOptions.CultureInvariant);

    internal static IReadOnlyList<HlsxMeshWebGlInputBinding> ReadInputs(string source, IReadOnlyList<HlsxMeshSpirvInputBinding> inputs)
    {
        Dictionary<uint, HlsxMeshSpirvInputBinding> expected = inputs.ToDictionary(input => input.Location);
        List<HlsxMeshWebGlInputBinding> result = [];
        foreach(Match match in VertexInput.Matches(source))
        {
            Match location = Location.Match(match.Groups["layout"].Value);
            if(!location.Success || !uint.TryParse(location.Groups["value"].Value, out uint index) || !expected.Remove(index, out HlsxMeshSpirvInputBinding? input) || !string.IsNullOrWhiteSpace(match.Groups["extra"].Value))
                throw new InvalidOperationException($"Unexpected GLSL ES vertex input: {match.Value}");
            string type = match.Groups["type"].Value;
            if(type != GlslType(input.TypeLayout))
                throw new InvalidOperationException($"GLSL ES input at location {index} changed type to '{type}'.");
            result.Add(new(input.Binding, index, match.Groups["name"].Value, type));
        }
        if(expected.Count != 0)
            throw new InvalidOperationException("GLSL ES translation did not preserve every reflected vertex input location.");
        return result.OrderBy(input => input.Location).ToArray();
    }

    internal static IReadOnlyList<HlsxWebGlMeshUniformLayout> ReadBuffers(string vertex, string fragment, byte[] vertexSpirv, byte[] fragmentSpirv, IReadOnlyList<HlsxWebGlUniformBlock> blocks)
    {
        Dictionary<string, HlsxWebGlMeshUniformLayout> result = new(StringComparer.Ordinal);
        ReadStage(vertex, vertexSpirv);
        ReadStage(fragment, fragmentSpirv);
        if(result.Count != blocks.Count)
            throw new InvalidOperationException("Not every WebGL uniform block has a verified std140 layout.");
        return blocks.Select(block => result[block.Name]).ToArray();

        void ReadStage(string source, byte[] binary)
        {
            var resources = HlsxSpirvReflection.ReadResourceLayouts(binary).Where(resource => resource.Kind == HlsxSpirvResourceKind.UniformBuffer).ToArray();
            if(resources.Any(resource => resource.IsDescriptorArray || resource.DescriptorSet != 0))
                throw new InvalidOperationException("WebGL mesh reflection supports only non-array uniform buffers in descriptor set zero.");
            HashSet<uint> consumed = [];
            foreach(Match declaration in Block.Matches(source))
            {
                string name = declaration.Groups["name"].Value;
                var metadata = blocks.SingleOrDefault(block => block.Name == name) ?? throw new InvalidOperationException($"Unknown GLSL ES block '{name}'.");
                var candidates = resources.Where(resource => resource.Name == metadata.SourceName && resource.Binding == (uint)metadata.SpirvBinding).ToArray();
                if(candidates.Length != 1 || !consumed.Add(candidates[0].Id) || candidates[0].BufferLayout is not { } layout)
                    throw new InvalidOperationException($"Missing or ambiguous SPIR-V layout for '{name}'.");
                ulong bytes = VerifyBlock(source, declaration, layout);
                if(result.TryGetValue(name, out var existing))
                {
                    if(existing.ByteCount != bytes)
                        throw new InvalidOperationException($"Conflicting GLSL ES buffer size for '{name}'.");
                }
                else
                    result.Add(name, new(metadata, layout, bytes));
            }
            if(consumed.Count != resources.Length)
                throw new InvalidOperationException("GLSL ES translation did not preserve every reflected uniform buffer.");
        }
    }

    static ulong VerifyBlock(string source, Match declaration, HlsxSpirvTypeLayout layout)
    {
        string name = declaration.Groups["name"].Value;
        InvalidOperationException Unsupported() => new($"GLSL ES block '{name}' is outside the verified flat numeric std140 layout contract: {declaration.Value}");
        string[] qualifiers = declaration.Groups["layout"].Value.Split(',').Select(value => value.Trim()).ToArray();
        if(!qualifiers.Contains("std140") || qualifiers.Any(value => value is not ("std140" or "row_major" or "column_major")) || (qualifiers.Contains("row_major") && qualifiers.Contains("column_major")))
            throw Unsupported();
        HlsxSpirvMatrixMajor major = HlsxSpirvMatrixMajor.Column;
        foreach(Match match in DefaultMajor.Matches(source[..declaration.Index]))
            major = ParseMajor(match.Groups["major"].Value);
        if(qualifiers.Contains("row_major"))
            major = HlsxSpirvMatrixMajor.Row;
        if(qualifiers.Contains("column_major"))
            major = HlsxSpirvMatrixMajor.Column;
        string[] members = declaration.Groups["body"].Value.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        if(layout.Kind != HlsxSpirvTypeKind.Structure || members.Length != layout.Members.Count || members.Length == 0)
            throw Unsupported();
        ulong offset = 0;
        for(int index = 0; index < members.Length; index++)
        {
            Match member = Member.Match(members[index]);
            HlsxSpirvBufferMember reflected = layout.Members[index];
            if(!member.Success || member.Groups["name"].Value != reflected.Name || reflected.TypeLayout is not { } type || member.Groups["type"].Value != GlslType(type))
                throw Unsupported();
            ulong alignment;
            ulong size;
            if(type.Kind == HlsxSpirvTypeKind.Matrix)
            {
                HlsxSpirvMatrixMajor memberMajor = member.Groups["major"].Success ? ParseMajor(member.Groups["major"].Value) : major;
                if(type.MatrixMajor != memberMajor || type.Stride != Std140Alignment || type.ElementCount is not ulong columns || type.ElementType?.ElementCount is not ulong rows)
                    throw Unsupported();
                alignment = Std140Alignment;
                size = checked((memberMajor == HlsxSpirvMatrixMajor.Row ? rows : columns) * Std140Alignment);
            }
            else
            {
                if(member.Groups["major"].Success)
                    throw Unsupported();
                ulong components = type.Kind == HlsxSpirvTypeKind.Vector ? type.ElementCount!.Value : 1;
                alignment = components == 3 ? Std140Alignment : components * ScalarBytes;
                size = components * ScalarBytes;
            }
            offset = Align(offset, alignment);
            if(reflected.Offset != offset)
                throw Unsupported();
            offset = checked(offset + size);
        }
        return Align(offset, Std140Alignment);
    }

    static HlsxSpirvMatrixMajor ParseMajor(string value) => value == "row_major" ? HlsxSpirvMatrixMajor.Row : HlsxSpirvMatrixMajor.Column;
    static ulong Align(ulong value, ulong alignment) => checked((value + alignment - 1) / alignment * alignment);

    static string GlslType(HlsxSpirvTypeLayout type)
    {
        if(type.Kind == HlsxSpirvTypeKind.Matrix && type.ElementType is { Kind: HlsxSpirvTypeKind.Vector, ElementType: { Kind: HlsxSpirvTypeKind.FloatingPoint, BitWidth: 32 }, ElementCount: >= 2 and <= 4 } column && type.ElementCount is >= 2 and <= 4)
            return type.ElementCount == column.ElementCount ? $"mat{type.ElementCount}" : $"mat{type.ElementCount}x{column.ElementCount}";
        bool vector = type.Kind == HlsxSpirvTypeKind.Vector;
        HlsxSpirvTypeLayout? scalar = vector ? type.ElementType : type;
        if(scalar?.BitWidth != 32 || (vector && type.ElementCount is not (>= 2 and <= 4)))
            throw new InvalidOperationException("Unsupported GLSL ES numeric type layout.");
        return scalar.Kind switch
        {
            HlsxSpirvTypeKind.FloatingPoint => vector ? $"vec{type.ElementCount}" : "float",
            HlsxSpirvTypeKind.SignedInteger => vector ? $"ivec{type.ElementCount}" : "int",
            HlsxSpirvTypeKind.UnsignedInteger => vector ? $"uvec{type.ElementCount}" : "uint",
            _ => throw new InvalidOperationException("Unsupported GLSL ES scalar type layout.")
        };
    }
}
