using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Editor;
using Hlsx.Language.Editor.Intellisense;
using Hlsx.Language.Mesh;
using Hlsx.Language.Vertex;
using Xunit;

namespace Hlsx.Tests.Mesh;

public sealed class HlsxMeshDeclarationTests
{
    [Fact]
    public void OrdinaryMeshShader_RequiresNoAuthoredVertexFunction()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0, 1); }";
        HlsxMeshDeclaration mesh = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        Assert.Equal("main", mesh.PixelEntryPoint);
        Assert.Equal("pixel", mesh.PixelParameterName);
        Assert.False(mesh.HasVertexDeformation);
        Assert.Empty(mesh.DeclaredAttributes);
        Assert.Null(HlsxVertexDeclarationParser.Parse(source));
    }

    [Fact]
    public void CustomAttributes_AreStronglyTypedAndOwnedByMeshDeclaration()
    {
        const string source = """
struct GrassAttributes
{
    float WindStrength;
    float PhaseOffset;
}
MeshVertexData BendGrass(MeshVertexData vertex, GrassAttributes grass) // [Vertex]
{
    vertex.LocalPosition.y += sin(grass.PhaseOffset) * grass.WindStrength;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(pixel.WorldNormal * 0.5 + 0.5, 1);
}
""";
        HlsxMeshDeclaration mesh = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        Assert.True(mesh.HasVertexDeformation);
        Assert.Equal("BendGrass", mesh.VertexEntryPoint);
        Assert.Equal("vertex", mesh.VertexParameterName);
        Assert.Equal("GrassAttributes", mesh.AttributesType);
        Assert.Equal("grass", mesh.AttributesParameterName);
        Assert.Collection(mesh.DeclaredAttributes, value => { Assert.Equal("WindStrength", value.Name); Assert.Equal("float", value.Type); }, value => { Assert.Equal("PhaseOffset", value.Name); Assert.Equal("float", value.Type); });
        Assert.Null(HlsxVertexDeclarationParser.Parse(source));
    }

    [Fact]
    public void ExistingGeneratedGeometry_RemainsUnchanged()
    {
        const string source = "VertexData Build(VertexData vertex) // [Vertex(Topology=Quad)]\n{ return vertex; }\nfloat4 main(PixelData pixel) : SV_TARGET { return pixel.Color; }";
        Assert.Null(HlsxMeshDeclarationParser.Parse(source));
        Assert.NotNull(HlsxVertexDeclarationParser.Parse(source));
    }

    [Fact]
    public void MeshStage_IsVisibleFromSharedDocumentWithoutPretendingToBeGeneratedGeometry()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.NotNull(document.MeshStage);
        Assert.Null(document.VertexStage);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
    }

    [Fact]
    public void CustomMeshAttributes_RejectUnsupportedAttributeType()
    {
        const string source = "struct Extra { float4x4 BadMatrix; }\nMeshVertexData Bend(MeshVertexData vertex, Extra attributes) // [Vertex]\n{ return vertex; }\nfloat4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }";
        List<HlsxDiagnostic> diagnostics = [];
        Assert.Null(HlsxMeshDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidMeshStage);
    }

    [Fact]
    public void CustomMeshAttributes_RequireARealSourceStruct()
    {
        const string source = "class Extra { float WindStrength; }\nMeshVertexData Bend(MeshVertexData vertex, Extra attributes) // [Vertex]\n{ return vertex; }\nfloat4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }";
        List<HlsxDiagnostic> diagnostics = [];
        Assert.Null(HlsxMeshDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidMeshStage);
    }

    [Fact]
    public void MeshAnnotation_DoesNotAcceptGeneratedGeometryOptions()
    {
        const string source = "MeshVertexData Bend(MeshVertexData vertex) // [Vertex(Topology=Quad)]\n{ return vertex; }\nfloat4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }";
        List<HlsxDiagnostic> diagnostics = [];
        Assert.Null(HlsxMeshDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidMeshStage);
    }

    [Fact]
    public void MeshVertexWithoutMeshPixel_ReportsAnActionableError()
    {
        const string source = "MeshVertexData Bend(MeshVertexData vertex) // [Vertex]\n{ return vertex; }";
        List<HlsxDiagnostic> diagnostics = [];
        Assert.Null(HlsxMeshDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Message.Contains("requires main", StringComparison.Ordinal));
    }

    [Fact]
    public void MeshAuthoringTypes_AppearInEditorCatalogWithExpectedMembers()
    {
        Assert.Contains("MeshVertexData", HlsxSyntaxCatalog.AuthoringTypes);
        Assert.Contains("MeshPixelData", HlsxSyntaxCatalog.AuthoringTypes);
        Assert.True(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers("MeshVertexData", out IReadOnlyList<HlsxAuthoringTypeMember> vertices));
        Assert.True(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers("MeshPixelData", out IReadOnlyList<HlsxAuthoringTypeMember> pixels));
        Assert.Contains(vertices, field => field.Name == "LocalPosition" && field.Type == "float3");
        Assert.Contains(pixels, field => field.Name == "WorldNormal" && field.Type == "float3");
        Assert.DoesNotContain(vertices, field => field.Name == "WindStrength");
    }
}
