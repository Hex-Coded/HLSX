using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;
using Xunit;

namespace Hlsx.Tests.Mesh;

// Compiler-side half of the supplied-mesh GPU fixtures. These are genuine
// existing HLSX authoring forms, not new public shader syntax.
public sealed class HlsxSuppliedMeshParityFixturesTests
{
    static readonly HlsxMeshTransformBindings Transforms = new("FixtureObjectToWorld", "FixtureWorldToClip", "FixtureNormalMatrix");

    [Fact]
    public void IndexedUvQuad_RequiresOnlyThePositionAndFirstUvStream()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }");
        Assert.Equal(new[] { "POSITION0", "TEXCOORD0" }, shader.VertexBindings.Select(binding => binding.Semantic));
        Assert.Equal(new[] { "float3", "float2" }, shader.VertexBindings.Select(binding => binding.Input.Type));
        Assert.Contains("meshPixel.UV0 = meshVertex.UV0;", shader.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("meshPixel.WorldNormal", shader.Source, StringComparison.Ordinal);
        HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD0", "float2")
        ]);
    }

    [Fact]
    public void WorldNormalMesh_UsesTheHostNormalMatrix_NotThePositionMatrix()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldNormal * 0.5 + 0.5, 1.0); }");
        Assert.Equal(new[] { "POSITION0", "NORMAL0" }, shader.VertexBindings.Select(binding => binding.Semantic));
        Assert.Contains("normalize(mul(meshVertex.LocalNormal, FixtureNormalMatrix))", shader.Source, StringComparison.Ordinal);
        Assert.Contains("mul(meshWorld, FixtureWorldToClip)", shader.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("float4 WorldTangent :", shader.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void DeformedIndexedMesh_PreservesDeclaredCustomSemanticPositions()
    {
        const string source = """
struct Extra { float2 Unused; float2 Bending; };
MeshVertexData Bend(MeshVertexData vertex, Extra values) // [Vertex]
{
    vertex.LocalPosition.xy += values.Bending;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }
""";
        HlsxMeshPreparedHlsl shader = Prepare(source);
        Assert.Equal(new[] { "POSITION0", "TEXCOORD0", "TEXCOORD3" }, shader.VertexBindings.Select(binding => binding.Semantic));
        Assert.Contains("meshVertex = Bend(meshVertex, customAttributes);", shader.Source, StringComparison.Ordinal);
        HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD0", "float2"),
            new HlsxMeshProvidedInput("TEXCOORD3", "float2")
        ]);
        Assert.Throws<InvalidDataException>(() => HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD0", "float2"),
            new HlsxMeshProvidedInput("TEXCOORD2", "float2")
        ]));
    }

    [Fact]
    public void TangentMesh_RequiresOnlyTheDeclaredTangentAndPosition()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return pixel.WorldTangent; }");
        Assert.Equal(new[] { "POSITION0", "TANGENT0" }, shader.VertexBindings.Select(binding => binding.Semantic));
        Assert.Contains("meshVertex.Tangent.w * meshHandedness", shader.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("float3 LocalNormal : NORMAL0;", shader.Source, StringComparison.Ordinal);
    }

    static HlsxMeshPreparedHlsl Prepare(string source)
    {
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        return HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
    }
}
