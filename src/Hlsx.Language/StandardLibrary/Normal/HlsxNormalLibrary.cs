using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Hlsx.Language.ShaderLanguage;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.Normal;

public static class HlsxNormalLibrary
{
    const string Namespace = "Normal";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        Function(
            "FromHeight",
            [
                new HlsxStandardLibraryOverload(
                    "float3 Normal.FromHeight(float height)",
                    """
float3 _Normal_FromHeight(float height)
{
    float heightDx = ddx(height);
    float heightDy = ddy(height);
    return normalize(float3(-heightDx, -heightDy, 1.0));
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives),
                new HlsxStandardLibraryOverload(
                    "float3 Normal.FromHeight(float height, float strength)",
                    """
float3 _Normal_FromHeight(float height, float strength)
{
    float heightDx = ddx(height) * strength;
    float heightDy = ddy(height) * strength;
    return normalize(float3(-heightDx, -heightDy, 1.0));
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives)
            ],
            Docs.Function(
                "Builds a screen-derivative normal from a scalar height field for procedural fake lighting.",
                range: "Normalized float3",
                equivalent: "normalize(float3(-ddx(height) * strength, -ddy(height) * strength, 1))",
                warning: "This uses screen-space derivatives, requires the pixel stage, and is not a tangent-space normal-map reconstruction helper.",
                example: "float3 normal = Normal.FromHeight(height, 80.0);",
                facts:
                [
                    Docs.Positive("Default strength", "1.0"),
                    Docs.Info("Common use", "Light noise, SDF-derived height, or other procedural scalar fields as if they were raised surfaces")
                ])),
        Function(
            "FromTangentMap",
            [
                new HlsxStandardLibraryOverload(
                    "float3 Normal.FromTangentMap(float3 sampledNormal, float3 worldNormal, float4 worldTangent)",
                    """
float3 _Normal_FromTangentMap(float3 sampledNormal, float3 worldNormal, float4 worldTangent)
{
    float3 n = normalize(worldNormal);
    float3 t = normalize(worldTangent.xyz - n * dot(n, worldTangent.xyz));
    float3 b = normalize(cross(n, t)) * worldTangent.w;
    float3 tangentNormal = sampledNormal * 2.0 - 1.0;
    return normalize(t * tangentNormal.x + b * tangentNormal.y + n * tangentNormal.z);
}
""")
            ],
            Docs.Function(
                "Transforms a sampled tangent-space normal-map color into a world-space normal.",
                range: "Normalized float3",
                equivalent: "normalize(T * (sample.r * 2 - 1) + B * (sample.g * 2 - 1) + N * (sample.b * 2 - 1))",
                warning: "The sampled normal must be in 0..1, the world tangent must have a valid direction, and its w component is tangent-frame handedness. Degenerate UV tangents are not repaired.",
                example: "float3 normal = Normal.FromTangentMap(normalTexture.Sample(normalSampler, pixel.UV0).xyz, pixel.WorldNormal, pixel.WorldTangent);",
                facts:
                [
                    Docs.Info("Coordinate space", "World-space normal and tangent inputs; RGB normal map is tangent space"),
                    Docs.Info("Tangent handedness", "worldTangent.w scales the binormal")
                ]))
    });

    static HlsxStandardLibrarySymbol Function(string name, IReadOnlyList<HlsxStandardLibraryOverload> overloads, HlsxDocumentation documentation, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, overloads, documentation, string.Join("\n", overloads.Select(overload => overload.Hlsl)), dependencies);
}
