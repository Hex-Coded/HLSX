using Hlsx.Language.Mesh;
using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Mesh.Backends.Hlsl;

/// <summary>
/// Backend-facing HLSL lowering for high-level mesh shaders. No host-specific graphics types,
/// register assignments, vertex-buffer layouts or draw operations are introduced here.
/// </summary>
public static class HlsxHlslMeshSourceTransform
{
    public const string GeneratedVertexEntryPoint = "Hlsx_MeshVertexMain";

    static readonly IReadOnlyDictionary<string, string> InputSemantics = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["LocalPosition"] = "POSITION0",
        ["LocalNormal"] = "NORMAL0",
        ["Tangent"] = "TANGENT0",
        ["UV0"] = "TEXCOORD0",
        ["UV1"] = "TEXCOORD1",
        ["Color"] = "COLOR0"
    };

    static readonly IReadOnlyDictionary<string, string> PixelSemantics = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["LocalPosition"] = "TEXCOORD0",
        ["WorldPosition"] = "TEXCOORD1",
        ["WorldNormal"] = "TEXCOORD2",
        ["WorldTangent"] = "TEXCOORD3",
        ["UV0"] = "TEXCOORD4",
        ["UV1"] = "TEXCOORD5",
        ["Color"] = "COLOR0"
    };

    static readonly IReadOnlyDictionary<string, string> StandardTypes = HlsxMeshAuthoringFields.Vertex.ToDictionary(x => x.Name, x => x.Type, StringComparer.Ordinal);
    static readonly IReadOnlyDictionary<string, string> PixelTypes = HlsxMeshAuthoringFields.Pixel.ToDictionary(x => x.Name, x => x.Type, StringComparer.Ordinal);

    public static HlsxMeshPreparedHlsl Prepare(string? source, HlsxMeshDeclaration declaration, HlsxMeshTransformBindings transforms)
    {
        return PrepareCore(source, declaration, transforms, null, null);
    }

    /// <summary>Host-side physical vertex decoding before the authored mesh deformation and interpolation.
    /// The callback receives the logical binding and its generated native input expression.
    /// It returns an HLSL expression in the logical input type; null preserves the default binding.
    /// </summary>
    public static HlsxMeshPreparedHlsl Prepare(string? source, HlsxMeshDeclaration declaration, HlsxMeshTransformBindings transforms, Func<HlsxMeshInputBinding, string, string?> decodeInput)
    {
        if(decodeInput == null)
            throw new ArgumentNullException(nameof(decodeInput));
        return PrepareCore(source, declaration, transforms, null, decodeInput);
    }

    /// <summary>
    /// Generates the same authored mesh shader with an instance-indexed vertex
    /// entry point. The rendering host owns the instance buffer declaration,
    /// binding, shader compilation and resource lifetime. No HLSX syntax changes.
    /// </summary>
    public static HlsxMeshPreparedHlsl PrepareInstanced(string? source, HlsxMeshDeclaration declaration, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings instances)
    {
        ValidateInstanceBindings(transforms, instances);
        return PrepareCore(source, declaration, transforms, instances, null);
    }

    /// <summary>Assigns compact, explicit SPIR-V vertex locations to the lowered inputs, in VertexBindings order.</summary>
    public static HlsxMeshPreparedHlsl PrepareForSpirv(string? source, HlsxMeshDeclaration declaration, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances = null)
    {
        if(instances is not null)
            ValidateInstanceBindings(transforms, instances);
        return PrepareCore(source, declaration, transforms, instances, null, true);
    }

    static void ValidateInstanceBindings(HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings instances)
    {
        if(instances is null)
            throw new ArgumentNullException(nameof(instances));
        if(transforms is null)
            throw new ArgumentNullException(nameof(transforms));
        ValidateExpression(instances.Array, nameof(instances.Array));
        ValidateExpression(instances.ObjectToWorldMember, nameof(instances.ObjectToWorldMember));
        ValidateExpression(instances.NormalToWorldMember, nameof(instances.NormalToWorldMember));
        if(!Regex.IsMatch(transforms.ObjectToWorld, @"\A[A-Za-z_][A-Za-z_0-9]*\z") || !Regex.IsMatch(transforms.NormalToWorld, @"\A[A-Za-z_][A-Za-z_0-9]*\z") || transforms.ObjectToWorld == transforms.NormalToWorld || transforms.ObjectToWorld == transforms.WorldToClip || transforms.NormalToWorld == transforms.WorldToClip)
            throw new ArgumentException("Instance matrix local names must be distinct identifiers, separate from the view-projection matrix.", nameof(transforms));
    }

    static HlsxMeshPreparedHlsl PrepareCore(string? source, HlsxMeshDeclaration declaration, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances, Func<HlsxMeshInputBinding, string, string?>? decodeInput, bool explicitSpirvLocations = false)
    {
        if(declaration == null)
            throw new ArgumentNullException(nameof(declaration));
        if(transforms == null)
            throw new ArgumentNullException(nameof(transforms));
        ValidateExpression(transforms.ObjectToWorld, nameof(transforms.ObjectToWorld));
        ValidateExpression(transforms.WorldToClip, nameof(transforms.WorldToClip));
        ValidateExpression(transforms.NormalToWorld, nameof(transforms.NormalToWorld));
        if(transforms.WorldPositionOrigin != null)
            ValidateExpression(transforms.WorldPositionOrigin, nameof(transforms.WorldPositionOrigin));

        string authorSource = source ?? "";
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(authorSource, declaration);
        StringBuilder result = new(authorSource.Length + 2500);
        IReadOnlyList<HlsxMeshInputBinding> bindings = CreateBindings(requirements, declaration);
        AppendAuthoringTypes(result, requirements, bindings, explicitSpirvLocations);
        result.AppendLine().AppendLine(authorSource).AppendLine();
        AppendVertexWrapper(result, declaration, requirements, transforms, instances, bindings, decodeInput);
        return new HlsxMeshPreparedHlsl(result.ToString(), GeneratedVertexEntryPoint, declaration.PixelEntryPoint, requirements, bindings);
    }

    static void ValidateExpression(string expression, string name)
    {
        if(string.IsNullOrWhiteSpace(expression) || !Regex.IsMatch(expression, @"\A[A-Za-z_][A-Za-z_0-9]*(\.[A-Za-z_][A-Za-z_0-9]*)*\z"))
            throw new ArgumentException("Expected a host-supplied matrix symbol or member path.", name);
    }

    static IReadOnlyList<HlsxMeshInputBinding> CreateBindings(HlsxMeshRequirementPlan plan, HlsxMeshDeclaration declaration)
    {
        List<HlsxMeshInputBinding> result = new(plan.VertexInputs.Count);
        foreach(HlsxMeshRequiredInput input in plan.VertexInputs)
        {
            if(!input.IsCustom)
            {
                result.Add(new HlsxMeshInputBinding(input, InputSemantics[input.Name]));
                continue;
            }

            // Custom semantic slots are stable by declaration order, not by the
            // subset read by the current shader. Removing an unrelated field
            // from the shader must not silently rebind a surviving attribute.
            int declaredIndex = -1;
            for(int i = 0; i < declaration.DeclaredAttributes.Count; i++)
            {
                HlsxMeshAttribute declared = declaration.DeclaredAttributes[i];
                if(declared.Name == input.Name && declared.Type == input.Type)
                {
                    declaredIndex = i;
                    break;
                }
            }
            if(declaredIndex < 0)
                throw new InvalidOperationException($"Required custom mesh attribute '{input.Name}' is missing from the declaration.");
            result.Add(new HlsxMeshInputBinding(input, "TEXCOORD" + (declaredIndex + 2).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        return Array.AsReadOnly(result.ToArray());
    }

    static void AppendAuthoringTypes(StringBuilder result, HlsxMeshRequirementPlan plan, IReadOnlyList<HlsxMeshInputBinding> bindings, bool explicitSpirvLocations)
    {
        result.AppendLine("struct MeshVertexData").AppendLine("{");
        foreach(KeyValuePair<string, string> member in StandardTypes)
            result.Append("    ").Append(member.Value).Append(' ').Append(member.Key).AppendLine(";");
        result.AppendLine("};").AppendLine();

        result.AppendLine("struct MeshPixelData").AppendLine("{").AppendLine("    float4 Position : SV_POSITION;");
        foreach(string field in plan.PixelFields)
            result.Append("    ").Append(PixelTypes[field]).Append(' ').Append(field).Append(" : ").Append(PixelSemantics[field]).AppendLine(";");
        result.AppendLine("};").AppendLine();

        result.AppendLine("struct Hlsx_MeshInput").AppendLine("{");
        int customIndex = 0;
        for(int index = 0; index < bindings.Count; index++)
        {
            HlsxMeshInputBinding binding = bindings[index];
            string member = binding.Input.IsCustom ? "Custom" + customIndex++ : binding.Input.Name;
            result.Append("    ");
            if(explicitSpirvLocations)
                result.Append("[[vk::location(").Append(index.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(")]] ");
            result.Append(binding.Input.Type).Append(' ').Append(member).Append(" : ").Append(binding.Semantic).AppendLine(";");
        }
        result.AppendLine("};");
    }

    static void AppendVertexWrapper(StringBuilder result, HlsxMeshDeclaration declaration, HlsxMeshRequirementPlan plan, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances, IReadOnlyList<HlsxMeshInputBinding> bindings, Func<HlsxMeshInputBinding, string, string?>? decodeInput)
    {
        HashSet<string> inputs = new(plan.VertexInputs.Where(x => !x.IsCustom).Select(x => x.Name), StringComparer.Ordinal);
        HashSet<string> pixels = new(plan.PixelFields, StringComparer.Ordinal);
        result.Append("MeshPixelData ").Append(GeneratedVertexEntryPoint);
        if(instances is null)
            result.AppendLine("(Hlsx_MeshInput meshInput)");
        else
            result.AppendLine("(Hlsx_MeshInput meshInput, uint Hlsx_MeshInstanceId : SV_InstanceID)");
        result.AppendLine("{");
        if(instances is not null)
        {
            result.Append("    row_major float4x4 ").Append(transforms.ObjectToWorld).Append(" = ").Append(instances.Array).Append("[Hlsx_MeshInstanceId].").Append(instances.ObjectToWorldMember).AppendLine(";");
            result.Append("    row_major float3x3 ").Append(transforms.NormalToWorld).Append(" = (float3x3)").Append(instances.Array).Append("[Hlsx_MeshInstanceId].").Append(instances.NormalToWorldMember).AppendLine(";");
        }
        result.AppendLine("    MeshVertexData meshVertex = (MeshVertexData)0;");
        foreach(string field in StandardTypes.Keys)
            if(inputs.Contains(field))
            {
                string expression = "meshInput." + field;
                if(decodeInput != null)
                    expression = decodeInput(bindings.First(x => !x.Input.IsCustom && x.Input.Name == field), expression) ?? expression;
                result.Append("    meshVertex.").Append(field).Append(" = ").Append(expression).AppendLine(";");
            }

        if(declaration.VertexEntryPoint != null)
        {
            if(declaration.AttributesType != null)
            {
                result.Append("    ").Append(declaration.AttributesType).Append(" customAttributes = (").Append(declaration.AttributesType).AppendLine(")0;");
                int customIndex = 0;
                foreach(HlsxMeshInputBinding binding in bindings.Where(x => x.Input.IsCustom))
                {
                    string expression = "meshInput.Custom" + customIndex++;
                    result.Append("    customAttributes.").Append(binding.Input.Name).Append(" = ").Append(decodeInput?.Invoke(binding, expression) ?? expression).AppendLine(";");
                }
                result.Append("    meshVertex = ").Append(declaration.VertexEntryPoint).AppendLine("(meshVertex, customAttributes);");
            }
            else
                result.Append("    meshVertex = ").Append(declaration.VertexEntryPoint).AppendLine("(meshVertex);");
        }

        result.Append("    float4 meshWorld = mul(float4(meshVertex.LocalPosition, 1.0), ").Append(transforms.ObjectToWorld).AppendLine(");");
        result.AppendLine("    MeshPixelData meshPixel = (MeshPixelData)0;");
        result.Append("    meshPixel.Position = mul(meshWorld, ").Append(transforms.WorldToClip).AppendLine(");");
        if(pixels.Contains("LocalPosition"))
            result.AppendLine("    meshPixel.LocalPosition = meshVertex.LocalPosition;");
        if(pixels.Contains("WorldPosition"))
        {
            result.Append("    meshPixel.WorldPosition = meshWorld.xyz");
            if(transforms.WorldPositionOrigin != null)
                result.Append(" + ").Append(transforms.WorldPositionOrigin);
            result.AppendLine(";");
        }
        if(pixels.Contains("WorldNormal"))
            result.Append("    meshPixel.WorldNormal = normalize(mul(meshVertex.LocalNormal, ").Append(transforms.NormalToWorld).AppendLine("));");
        if(pixels.Contains("WorldTangent"))
        {
            result.Append("    float3 meshTangent = normalize(mul(meshVertex.Tangent.xyz, (float3x3)").Append(transforms.ObjectToWorld).AppendLine("));");
            result.Append("    float meshHandedness = determinant((float3x3)").Append(transforms.ObjectToWorld).AppendLine(") < 0.0 ? -1.0 : 1.0;");
            result.AppendLine("    meshPixel.WorldTangent = float4(meshTangent, meshVertex.Tangent.w * meshHandedness);");
        }
        foreach(string field in new[] { "UV0", "UV1", "Color" })
            if(pixels.Contains(field))
                result.Append("    meshPixel.").Append(field).Append(" = meshVertex.").Append(field).AppendLine(";");
        result.AppendLine("    return meshPixel;").AppendLine("}");
    }
}
