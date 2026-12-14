using Hlsx.Language.Mesh;
using Xunit;

namespace Hlsx.Tests.Mesh;

public sealed class HlsxMeshRequirementAnalyzerTests
{
    [Fact]
    public void MinimalTexturedMesh_OnlyRequiresPositionAndUv0()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0, 1); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Equal(new[] { "LocalPosition", "UV0" }, requirements.VertexInputs.Select(x => x.Name));
        Assert.Equal(new[] { "UV0" }, requirements.PixelFields);
    }

    [Fact]
    public void CustomAttributes_OnlyUsedFieldsReachTheGpuSignature()
    {
        const string source = """
struct GrassAttributes { float WindStrength; float PhaseOffset; float Unused; };
float BendAmount(GrassAttributes data) { return data.WindStrength; }
MeshVertexData Bend(MeshVertexData vertex, GrassAttributes grass) // [Vertex]
{
    vertex.LocalPosition.y += BendAmount(grass);
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Equal(new[] { "LocalPosition", "WindStrength" }, requirements.VertexInputs.Select(x => x.Name));
        Assert.Empty(requirements.PixelFields);
    }

    [Fact]
    public void PixelHelper_TracksTransitiveWorldNormalDependencies()
    {
        const string source = """
float3 NormalColor(MeshPixelData value) { return value.WorldNormal * 0.5 + 0.5; }
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(NormalColor(pixel), 1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Equal(new[] { "LocalPosition", "LocalNormal" }, requirements.VertexInputs.Select(x => x.Name));
        Assert.Equal(new[] { "WorldNormal" }, requirements.PixelFields);
    }

    [Fact]
    public void NestedPixelHelpers_DoNotRequireUnrelatedAttributes()
    {
        const string source = """
float3 NormalColor(MeshPixelData value) { return value.WorldNormal * 0.5 + 0.5; }
float3 BlendNormal(MeshPixelData value, float3 other) { return value.WorldNormal + other; }
float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(BlendNormal(pixel, NormalColor(pixel)), 1);
}
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Equal(new[] { "LocalPosition", "LocalNormal" }, requirements.VertexInputs.Select(x => x.Name));
        Assert.Equal(new[] { "WorldNormal" }, requirements.PixelFields);
    }

    [Fact]
    public void PixelHelper_WithDirectMemberExpression_TracksBothRequirements()
    {
        const string source = """
float3 NormalColor(MeshPixelData value) { return value.WorldNormal; }
float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(NormalColor(pixel), pixel.WorldPosition.x);
}
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Equal(new[] { "LocalPosition", "LocalNormal" }, requirements.VertexInputs.Select(x => x.Name));
        Assert.Equal(new[] { "WorldPosition", "WorldNormal" }, requirements.PixelFields);
    }

    [Fact]
    public void PixelHelper_DoesNotHideASeparateWholeStructAlias()
    {
        const string source = """
float3 NormalColor(MeshPixelData value) { return value.WorldNormal; }
float4 main(MeshPixelData pixel) : SV_TARGET
{
    MeshPixelData copy = pixel;
    return float4(NormalColor(copy), 1);
}
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Contains(requirements.VertexInputs, x => x.Name == "UV0");
        Assert.Contains(requirements.VertexInputs, x => x.Name == "Tangent");
    }

    [Fact]
    public void UnknownHelper_WidensRequirementsRatherThanDroppingInputs()
    {
        const string source = """
struct Extra { float WindStrength; float PhaseOffset; };
MeshVertexData Bend(MeshVertexData vertex, Extra extra) // [Vertex]
{
    float amount = ExternalTransform(extra);
    vertex.LocalPosition.y += amount;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan requirements = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Contains(requirements.VertexInputs, x => x.Name == "WindStrength");
        Assert.Contains(requirements.VertexInputs, x => x.Name == "PhaseOffset");
    }
    [Fact]
    public void AliasedStruct_ConservativelyRetainsAllPossibleInputFields()
    {
        const string source = """
struct Extra { float WindStrength; float PhaseOffset; };
MeshVertexData Bend(MeshVertexData vertex, Extra extra) // [Vertex]
{
    Extra copy = extra;
    vertex.LocalPosition.y += copy.WindStrength;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan plan = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Contains(plan.VertexInputs, x => x.Name == "WindStrength");
        Assert.Contains(plan.VertexInputs, x => x.Name == "PhaseOffset");
    }

    [Fact]
    public void RasterPosition_DoesNotIntroduceExtraVertexInputs()
    {
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return pixel.Position; }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan plan = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Equal(new[] { "LocalPosition" }, plan.VertexInputs.Select(x => x.Name));
        Assert.Empty(plan.PixelFields);
    }
    [Fact]
    public void CommentedOutAttributeAccess_DoesNotRequestThatAttribute()
    {
        const string source = """
struct Extra { float WindStrength; float Unused; };
MeshVertexData Bend(MeshVertexData vertex, Extra extra) // [Vertex]
{
    vertex.LocalPosition.y += extra.WindStrength;
    // extra.Unused should not be considered used.
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan plan = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Equal(new[] { "LocalPosition", "WindStrength" }, plan.VertexInputs.Select(x => x.Name));
    }

    [Fact]
    public void PreprocessorSource_UsesConservativeRequirements()
    {
        const string source = """
#define GET_UV(value) value.UV0
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(GET_UV(pixel), 0, 1); }
""";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshRequirementPlan plan = HlsxMeshRequirementAnalyzer.Analyze(source, declaration);
        Assert.Contains(plan.VertexInputs, input => input.Name == "LocalNormal");
        Assert.Contains(plan.VertexInputs, input => input.Name == "UV0");
    }
}
