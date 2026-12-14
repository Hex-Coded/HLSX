using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;
using Xunit;

namespace Hlsx.Tests.Mesh;

public sealed class HlsxHlslMeshSourceTransformTests
{
    static readonly HlsxMeshTransformBindings Transforms = new("HostObjectToWorld", "HostWorldToClip", "HostNormalMatrix");

    [Fact]
    public void UnmodifiedTexturedMesh_EmitsOnlyPositionUvAndRasterUv()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0, 1); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl generated = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        Assert.Equal(HlsxHlslMeshSourceTransform.GeneratedVertexEntryPoint, generated.VertexEntryPoint);
        Assert.Equal("main", generated.PixelEntryPoint);
        Assert.Equal(new[] { "LocalPosition", "UV0" }, generated.Requirements.VertexInputs.Select(x => x.Name));
        Assert.Contains("float3 LocalPosition : POSITION0;", generated.Source);
        Assert.Contains("float2 UV0 : TEXCOORD0;", generated.Source);
        Assert.Contains("meshPixel.UV0 = meshVertex.UV0;", generated.Source);
        Assert.DoesNotContain("float3 LocalNormal : NORMAL0;", generated.Source);
        Assert.DoesNotContain("meshPixel.WorldNormal", generated.Source);
        Assert.DoesNotContain("_rasterTargetPosition", generated.Source);
        Assert.DoesNotContain("SV_VertexID", generated.Source);
        Assert.Contains("mul(meshWorld, HostWorldToClip)", generated.Source);
    }

    [Fact]
    public void NormalShader_UsesOnlyPositionAndNormalInputs()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldNormal * 0.5 + 0.5, 1); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl generated = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        Assert.Equal(new[] { "LocalPosition", "LocalNormal" }, generated.Requirements.VertexInputs.Select(x => x.Name));
        Assert.Contains("meshPixel.WorldNormal = normalize(mul(meshVertex.LocalNormal, HostNormalMatrix));", generated.Source);
        Assert.DoesNotContain("float2 UV0 : TEXCOORD0;", generated.Source);
    }

    [Fact]
    public void VertexDeformationAndCustomFields_UseOnlyReadInputs()
    {
        const string source = """
struct GrassAttributes { float WindStrength; float PhaseOffset; };
MeshVertexData Bend(MeshVertexData vertex, GrassAttributes grass) // [Vertex]
{
    vertex.LocalPosition.y += grass.WindStrength;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(0.2, 0.8, 0.1, 1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl generated = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        Assert.Equal(new[] { "LocalPosition", "WindStrength" }, generated.Requirements.VertexInputs.Select(x => x.Name));
        Assert.Contains("float WindStrength", generated.Source);
        Assert.Contains("float Custom0 : TEXCOORD2;", generated.Source);
        Assert.Contains(generated.VertexBindings, binding => binding.Input.IsCustom && binding.Input.Name == "WindStrength" && binding.Semantic == "TEXCOORD2");
        Assert.DoesNotContain("float Custom1 : TEXCOORD3;", generated.Source);
        Assert.Contains("customAttributes.WindStrength = meshInput.Custom0;", generated.Source);
        Assert.Contains("meshVertex = Bend(meshVertex, customAttributes);", generated.Source);
        Assert.True(generated.Source.IndexOf("meshVertex = Bend", StringComparison.Ordinal) < generated.Source.IndexOf("float4 meshWorld", StringComparison.Ordinal));
    }

    [Fact]
    public void CustomFieldWithSameNameAsStandardField_DoesNotMergeBindings()
    {
        const string source = """
struct Extra { float2 UV0; };
MeshVertexData Deform(MeshVertexData vertex, Extra extra) // [Vertex]
{
    vertex.LocalPosition.x += extra.UV0.x;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0, 1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl generated = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        Assert.Equal(2, generated.Requirements.VertexInputs.Count(x => x.Name == "UV0"));
        Assert.Contains("float2 UV0 : TEXCOORD0;", generated.Source);
        Assert.Contains("float2 Custom0 : TEXCOORD2;", generated.Source);
        Assert.Contains("customAttributes.UV0 = meshInput.Custom0;", generated.Source);
    }

    [Fact]
    public void TangentOnlyShader_DoesNotRequireAnUnreferencedNormalOrUv()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return pixel.WorldTangent; }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl generated = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        Assert.Equal(new[] { "LocalPosition", "Tangent" }, generated.Requirements.VertexInputs.Select(x => x.Name));
        Assert.Equal(new[] { "WorldTangent" }, generated.Requirements.PixelFields);
        Assert.Contains("float4 Tangent : TANGENT0;", generated.Source);
        Assert.Contains("meshVertex.Tangent.w * meshHandedness", generated.Source);
        Assert.Contains("determinant((float3x3)HostObjectToWorld) < 0.0 ? -1.0 : 1.0", generated.Source);
        Assert.DoesNotContain("float3 LocalNormal : NORMAL0;", generated.Source);
        Assert.DoesNotContain("float2 UV0 : TEXCOORD0;", generated.Source);
    }

    [Fact]
    public void BasicMesh_NeverNeedsNormalOrTangentInput()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0, 1); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl generated = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        Assert.Equal(2, generated.VertexBindings.Count);
        Assert.Equal("POSITION0", generated.VertexBindings[0].Semantic);
        Assert.Equal("TEXCOORD0", generated.VertexBindings[1].Semantic);
        Assert.Empty(generated.VertexBindings.Where(x => x.Input.IsCustom));
    }

    [Fact]
    public void NoMeshEntry_IsStillHandledByExistingGeneratedGeometryPipeline()
    {
        const string source = "VertexData Make(VertexData vertex) // [Vertex(Topology=Quad)]\n{ return vertex; }\nfloat4 main(PixelData pixel) : SV_TARGET { return pixel.Color; }";
        Assert.Null(HlsxMeshDeclarationParser.Parse(source));
    }

    [Fact]
    public void InvalidHostMatrixExpressions_AreRejected()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        Assert.Throws<ArgumentException>(() => HlsxHlslMeshSourceTransform.Prepare(source, declaration, new HlsxMeshTransformBindings("foo + bar", "HostWorldToClip", "HostNormalMatrix")));
    }

    [Fact]
    public void CustomSemantics_FollowDeclarationPositionsEvenWhenEarlierFieldsAreUnused()
    {
        const string source = """
struct Extra
{
    float2 UnusedFirst;
    float2 ActiveSecond;
    float2 UnusedThird;
    float2 ActiveFourth;
};
MeshVertexData Deform(MeshVertexData vertex, Extra extra) // [Vertex]
{
    vertex.LocalPosition.xy += extra.ActiveSecond + extra.ActiveFourth;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1, 1, 1, 1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl generated = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        Assert.Equal(new[] { "LocalPosition", "ActiveSecond", "ActiveFourth" }, generated.VertexBindings.Select(x => x.Input.Name));
        Assert.Equal(new[] { "POSITION0", "TEXCOORD3", "TEXCOORD5" }, generated.VertexBindings.Select(x => x.Semantic));
        Assert.Contains("float2 Custom0 : TEXCOORD3;", generated.Source);
        Assert.Contains("float2 Custom1 : TEXCOORD5;", generated.Source);
        Assert.DoesNotContain("TEXCOORD2;", generated.Source);
        Assert.DoesNotContain("TEXCOORD4;", generated.Source);
    }

    [Fact]
    public void CustomSemantics_DoNotShiftWhenShaderStopsReadingAnEarlierField()
    {
        const string template = """
struct Extra { float2 First; float2 Second; };
MeshVertexData Deform(MeshVertexData vertex, Extra extra) // [Vertex]
{
    vertex.LocalPosition.xy += EXTRA_EXPRESSION;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1, 1, 1, 1); }
""";
        string before = template.Replace("EXTRA_EXPRESSION", "extra.First + extra.Second", StringComparison.Ordinal);
        string after = template.Replace("EXTRA_EXPRESSION", "extra.Second", StringComparison.Ordinal);
        HlsxMeshPreparedHlsl withBoth = HlsxHlslMeshSourceTransform.Prepare(before, Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(before)), Transforms);
        HlsxMeshPreparedHlsl withSecondOnly = HlsxHlslMeshSourceTransform.Prepare(after, Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(after)), Transforms);
        Assert.Equal("TEXCOORD3", Assert.Single(withSecondOnly.VertexBindings.Where(x => x.Input.Name == "Second")).Semantic);
        Assert.Equal("TEXCOORD3", Assert.Single(withBoth.VertexBindings.Where(x => x.Input.Name == "Second")).Semantic);
        Assert.DoesNotContain(withSecondOnly.VertexBindings, x => x.Input.Name == "First");
    }
    [Fact]
    public void InstancedMeshWrapperRetainsPixelAndAttributeContractsAndUsesInstanceMatrices()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldNormal * 0.5 + 0.5, 1.0); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl regular = HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
        HlsxMeshPreparedHlsl instanced = HlsxHlslMeshSourceTransform.PrepareInstanced(source, declaration,
            new HlsxMeshTransformBindings("Hlsx_MeshInstanceObjectToWorld", "HostWorldToClip", "Hlsx_MeshInstanceNormalToWorld"),
            new HlsxMeshInstanceBindings("hostInstances", "world", "normalToWorld"));
        Assert.Equal(regular.PixelEntryPoint, instanced.PixelEntryPoint);
        Assert.Equal(regular.VertexEntryPoint, instanced.VertexEntryPoint);
        Assert.Equal(regular.VertexBindings.Select(x => (x.Input.Name, x.Semantic)),
            instanced.VertexBindings.Select(x => (x.Input.Name, x.Semantic)));
        Assert.Contains("uint Hlsx_MeshInstanceId : SV_InstanceID", instanced.Source);
        Assert.Contains("hostInstances[Hlsx_MeshInstanceId].world", instanced.Source);
        Assert.Contains("(float3x3)hostInstances[Hlsx_MeshInstanceId].normalToWorld", instanced.Source);
        Assert.Contains("normalize(mul(meshVertex.LocalNormal, Hlsx_MeshInstanceNormalToWorld))", instanced.Source);
        Assert.DoesNotContain("SV_InstanceID", regular.Source);
        Assert.DoesNotContain("register(b3)", instanced.Source); // The host owns bindings.
    }

    [Fact]
    public void InstancedTangentRetainsWorldHandednessIncludingReflections()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return pixel.WorldTangent; }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl prepared = HlsxHlslMeshSourceTransform.PrepareInstanced(source, declaration,
            new HlsxMeshTransformBindings("instanceWorld", "viewProjection", "instanceNormals"),
            new HlsxMeshInstanceBindings("buffers", "worldMatrix", "inverseTranspose"));
        Assert.Contains("meshVertex.Tangent.xyz, (float3x3)instanceWorld", prepared.Source);
        Assert.Contains("determinant((float3x3)instanceWorld) < 0.0 ? -1.0 : 1.0", prepared.Source);
        Assert.Contains("instanceNormals = (float3x3)buffers[Hlsx_MeshInstanceId].inverseTranspose", prepared.Source);
    }

    [Fact]
    public void InstancedMeshWrapperRejectsInvalidHostBindings()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldPosition, 1); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        var matrices = new HlsxMeshTransformBindings("Hlsx_MeshInstanceObjectToWorld", "HostWorldToClip", "Hlsx_MeshInstanceNormalToWorld");
        Assert.Throws<ArgumentException>(() => HlsxHlslMeshSourceTransform.PrepareInstanced(source, declaration,
            matrices, new HlsxMeshInstanceBindings("buffer[unsafe]", "world", "normalToWorld")));
        Assert.Throws<ArgumentException>(() => HlsxHlslMeshSourceTransform.PrepareInstanced(source, declaration,
            matrices, new HlsxMeshInstanceBindings("instances", "world + 1", "normalToWorld")));
    }

}
