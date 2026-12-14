using Hlsx.Language.Mesh;
using Hlsx.Language.Compilation.Spirv;

namespace Hlsx.Compiler;

/// <summary>Logical mesh inputs and transform bindings, with verified physical shader input locations for SPIR-V and GLSL ES.</summary>
public sealed class HlsxMeshPipelineLayout
{
    public HlsxMeshDeclaration Declaration { get; }
    public HlsxMeshRequirementPlan Requirements { get; }
    public IReadOnlyList<HlsxMeshInputBinding> VertexBindings { get; }
    public HlsxMeshTransformBindings Transforms { get; }
    public HlsxMeshInstanceBindings? Instances { get; }
    /// <summary>Actual emitted SPIR-V user vertex inputs, ordered by location. Null for other targets. Inputs removed by the compiler are not fabricated.</summary>
    public IReadOnlyList<HlsxMeshSpirvInputBinding>? SpirvVertexBindings { get; }

    /// <summary>Verified final GLSL ES input names, locations and types. Null for other targets.</summary>
    public IReadOnlyList<HlsxMeshWebGlInputBinding>? WebGlVertexBindings { get; }
    /// <summary>Verified flat std140 uniform layouts, including padded byte counts. Null for other targets.</summary>
    public IReadOnlyList<HlsxWebGlMeshUniformLayout>? WebGlUniformLayouts { get; }

    internal HlsxMeshPipelineLayout(HlsxMeshDeclaration declaration, HlsxMeshRequirementPlan requirements, IReadOnlyList<HlsxMeshInputBinding> vertexBindings, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances, IReadOnlyList<HlsxMeshSpirvInputBinding>? spirvVertexBindings = null, IReadOnlyList<HlsxMeshWebGlInputBinding>? webGlVertexBindings = null, IReadOnlyList<HlsxWebGlMeshUniformLayout>? webGlUniformLayouts = null)
    {
        Declaration = declaration;
        Requirements = requirements;
        VertexBindings = Array.AsReadOnly(vertexBindings.ToArray());
        Transforms = transforms;
        Instances = instances;
        SpirvVertexBindings = spirvVertexBindings == null ? null : Array.AsReadOnly(spirvVertexBindings.ToArray());
        WebGlVertexBindings = webGlVertexBindings == null ? null : Array.AsReadOnly(webGlVertexBindings.ToArray());
        WebGlUniformLayouts = webGlUniformLayouts == null ? null : Array.AsReadOnly(webGlUniformLayouts.ToArray());
    }

    const uint VertexExecutionModel = 0;
    const uint MeshScalarBitWidth = 32;

    internal HlsxMeshPipelineLayout WithSpirvVertexBindings(byte[] binary)
    {
        // The lowering explicitly assigned Location i to VertexBindings[i]. Never use the order or debug names of reflected variables to infer identity.
        IReadOnlyList<HlsxSpirvEntryPointInterface> entries = HlsxSpirvReflection.ReadEntryPointInterfaces(binary);
        if(entries.Count != 1 || entries[0].ExecutionModel != VertexExecutionModel)
            throw new InvalidOperationException("Expected exactly one SPIR-V vertex entry point for a mesh pipeline.");

        List<HlsxMeshSpirvInputBinding> reflected = new();
        HashSet<uint> locations = new();
        foreach(HlsxSpirvInterfaceVariable variable in entries[0].Inputs)
            ReadInput(variable.Element);
        return new(Declaration, Requirements, VertexBindings, Transforms, Instances, reflected.OrderBy(binding => binding.Location).ToArray());

        void ReadInput(HlsxSpirvInterfaceElement element)
        {
            if(element.BuiltIn.HasValue)
                return;
            if(element.Members.Count != 0)
            {
                // Only scalar/vector attributes are generated. Do not infer aggregate or inherited locations.
                if(element.TypeLayout.Kind != HlsxSpirvTypeKind.Structure || element.Location.HasValue || element.Component.HasValue || element.Index.HasValue)
                    throw new InvalidOperationException("Unexpected aggregate SPIR-V mesh vertex input layout.");
                foreach(HlsxSpirvInterfaceElement member in element.Members)
                    ReadInput(member);
                return;
            }
            if(element.Location is not uint location || location >= (uint)VertexBindings.Count || element.Component.GetValueOrDefault() != 0 || element.Index.GetValueOrDefault() != 0)
                throw new InvalidOperationException($"Unexpected SPIR-V mesh vertex input location: '{element.Name}' at {element.Location}.");
            HlsxMeshInputBinding logical = VertexBindings[(int)location];
            if(!locations.Add(location) || !MatchesType(logical.Input.Type, element.TypeLayout))
                throw new InvalidOperationException($"SPIR-V mesh input at location {location} does not uniquely match '{logical.Input.Name}' ({logical.Input.Type}).");
            reflected.Add(new(logical, location, element.TypeLayout));
        }
    }

    static bool MatchesType(string logicalType, HlsxSpirvTypeLayout physicalType)
    {
        int components = 1;
        if(logicalType.Length > 0 && logicalType[^1] is >= '2' and <= '4')
        {
            components = logicalType[^1] - '0';
            logicalType = logicalType[..^1];
        }
        HlsxSpirvTypeKind expected = logicalType switch
        {
            "float" => HlsxSpirvTypeKind.FloatingPoint,
            "int" => HlsxSpirvTypeKind.SignedInteger,
            "uint" => HlsxSpirvTypeKind.UnsignedInteger,
            _ => HlsxSpirvTypeKind.Unknown
        };
        if(expected == HlsxSpirvTypeKind.Unknown)
            return false;
        HlsxSpirvTypeLayout? scalar = physicalType;
        if(components != 1)
        {
            if(physicalType.Kind != HlsxSpirvTypeKind.Vector || physicalType.ElementCount != (ulong)components)
                return false;
            scalar = physicalType.ElementType;
        }
        return scalar != null && scalar.Kind == expected && scalar.BitWidth == MeshScalarBitWidth;
    }
}
