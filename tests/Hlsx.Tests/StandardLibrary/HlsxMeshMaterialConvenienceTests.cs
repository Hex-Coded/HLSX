using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests.StandardLibrary;

public sealed class HlsxMeshMaterialConvenienceTests
{
    [Fact]
    public void MaterialHelpers_AreRegisteredAndDocumented()
    {
        Assert.Equal("float3 Normal.FromTangentMap(float3 sampledNormal, float3 worldNormal, float4 worldTangent)", Assert.Single(HlsxStandardLibraryRegistry.ByPath["Normal.FromTangentMap"].Signatures));
        Assert.Equal("float3 Lighting.Lambert(float3 albedo, float3 normal, float3 lightDirection, float3 lightColor)", Assert.Single(HlsxStandardLibraryRegistry.ByPath["Lighting.Lambert"].Signatures));
        Assert.Equal("float3 Lighting.DirectPbr(float3 albedo, float metallic, float roughness, float3 normal, float3 viewDirection, float3 lightDirection, float3 lightColor)", Assert.Single(HlsxStandardLibraryRegistry.ByPath["Lighting.DirectPbr"].Signatures));
        foreach(string name in new[] { "Normal.FromTangentMap", "Lighting.Lambert", "Lighting.DirectPbr" })
        {
            HlsxStandardLibrarySymbol symbol = HlsxStandardLibraryRegistry.ByPath[name];
            Assert.True(symbol.Documentation.HasSummary);
            Assert.True(symbol.Documentation.HasExample);
            Assert.True(symbol.Documentation.HasFacts);
            Assert.All(symbol.Overloads, overload => Assert.Equal(HlsxShaderStageMask.AllStages, overload.AllowedStages));
        }
    }

    [Fact]
    public void SimpleLitMesh_RewritesOnlyReferencedLibraryFunctions()
    {
        const string source = """
float4 main(MeshPixelData pixel) : SV_TARGET
{
    float3 color = Lighting.Lambert(float3(0.7, 0.5, 0.2), pixel.WorldNormal, float3(0.4, 0.8, 0.3), float3(1.0, 1.0, 1.0));
    return float4(color, 1.0);
}
""";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.Contains("_Lighting_Lambert(", rewritten);
        Assert.DoesNotContain("_Lighting_DirectPbr(", rewritten);
        Assert.DoesNotContain("_Normal_FromTangentMap(", rewritten);
        Assert.Contains("_Lighting_Lambert(float3(0.7, 0.5, 0.2)", rewritten);
    }

    [Fact]
    public void NormalMappedPbrMesh_GeneratesOnlyUsedVertexAttributesAndEmitsHelpersOnce()
    {
        const string source = """
float4 main(MeshPixelData pixel) : SV_TARGET
{
    float3 N = Normal.FromTangentMap(float3(0.5, 0.5, 1.0), pixel.WorldNormal, pixel.WorldTangent);
    float3 V = normalize(float3(0.0, 0.0, 3.0) - pixel.WorldPosition);
    float3 lit = Lighting.DirectPbr(float3(0.7, 0.5, 0.2), 0.5, 0.35, N, V, float3(0.4, 0.8, 0.3), float3(1.0, 1.0, 1.0));
    return float4(lit, 1.0);
}
""";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.Equal(2, CountOccurrences(rewritten, "_Normal_FromTangentMap("));
        Assert.Equal(2, CountOccurrences(rewritten, "_Lighting_DirectPbr("));
        Assert.DoesNotContain("_Lighting_Lambert(", rewritten);
        HlsxMeshDeclaration mesh = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl prepared = HlsxHlslMeshSourceTransform.Prepare(rewritten, mesh, new HlsxMeshTransformBindings("ObjectToWorld", "WorldToClip", "NormalToWorld"));
        Assert.Contains("NORMAL0", prepared.Source);
        Assert.Contains("TANGENT0", prepared.Source);
        Assert.DoesNotContain("TEXCOORD0;", prepared.Source);
        Assert.Contains("meshPixel.WorldNormal", prepared.Source);
        Assert.Contains("meshPixel.WorldTangent", prepared.Source);
    }

    [Fact]
    public void MaterialHelpers_DoNotRequirePixelDerivativesOrExtraRuntimeResources()
    {
        const string source = """
MeshVertexData Deform(MeshVertexData vertex) // [Vertex]
{
    float3 lit = Lighting.Lambert(vertex.Color.rgb, vertex.LocalNormal, float3(0.0, 1.0, 0.0), float3(1.0, 1.0, 1.0));
    vertex.Color.rgb = lit;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return pixel.Color; }
""";
        Assert.NotNull(HlsxMeshDeclarationParser.Parse(source));
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.DoesNotContain("ddx(", rewritten);
        Assert.DoesNotContain("ddy(", rewritten);
    }

    static int CountOccurrences(string text, string value)
    {
        int count = 0;
        for(int offset = 0; offset < text.Length;)
        {
            int found = text.IndexOf(value, offset, StringComparison.Ordinal);
            if(found < 0) return count;
            count++;
            offset = found + value.Length;
        }
        return count;
    }
}
