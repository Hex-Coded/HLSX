using Hlsx.Language.Compilation;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxMeshLightingLibraryTests
{
    [Fact]
    public void MeshLightingHelpers_RewriteBeforeBackendCompilation()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float3 n = Normal.FromTangentMap(float3(0.5, 0.5, 1.0), float3(0.0, 0.0, 1.0), float4(1.0, 0.0, 0.0, 1.0));
    float3 diffuse = Lighting.Lambert(float3(0.8, 0.3, 0.2), n, float3(0.0, 0.0, 1.0), float3(2.0, 2.0, 2.0));
    float3 direct = Lighting.DirectPbr(float3(0.8, 0.3, 0.2), 0.1, 0.5, n, float3(0.0, 0.0, 1.0), float3(0.0, 0.0, 1.0), float3(2.0, 2.0, 2.0));
    return float4(diffuse + direct, 1.0);
}
""";

        string rewritten = HlsxSourcePreparation.PrepareForFlatStorageBackend(source).Source;
        Assert.Contains("float3 _Normal_FromTangentMap(float3 sampledNormal, float3 worldNormal, float4 worldTangent)", rewritten, StringComparison.Ordinal);
        Assert.Contains("float3 _Lighting_Lambert(float3 albedo, float3 normal, float3 lightDirection, float3 lightColor)", rewritten, StringComparison.Ordinal);
        Assert.Contains("float3 _Lighting_DirectPbr(float3 albedo, float metallic, float roughness, float3 normal, float3 viewDirection, float3 lightDirection, float3 lightColor)", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Normal.FromTangentMap", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Lighting.Lambert", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Lighting.DirectPbr", rewritten, StringComparison.Ordinal);
        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(rewritten));
    }

    [Fact]
    public void UnusedLightingFunctions_AreNotInjectedIntoOtherShaders()
    {
        string rewritten = HlsxStandardLibraryTransform.Rewrite("float4 main(float4 pos : SV_POSITION) : SV_TARGET { return float4(1.0, 0.0, 0.0, 1.0); }");
        Assert.DoesNotContain("_Lighting_Lambert", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("_Lighting_DirectPbr", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("_Normal_FromTangentMap", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void LightingFunctions_DocumentLinearColorAndDirectionConventions()
    {
        HlsxStandardLibrarySymbol lambert = HlsxStandardLibraryRegistry.ByPath["Lighting.Lambert"];
        HlsxStandardLibrarySymbol pbr = HlsxStandardLibraryRegistry.ByPath["Lighting.DirectPbr"];
        HlsxStandardLibrarySymbol mapped = HlsxStandardLibraryRegistry.ByPath["Normal.FromTangentMap"];
        Assert.Contains("Linear RGB", lambert.Documentation.Facts.Select(fact => fact.Value));
        Assert.Contains("Linear RGB", pbr.Documentation.Facts.Select(fact => fact.Value));
        Assert.Contains(mapped.Documentation.Facts, fact => fact.Value.StartsWith("World-space", StringComparison.Ordinal));
        Assert.Contains("worldTangent.w", mapped.Hlsl, StringComparison.Ordinal);
    }
}
