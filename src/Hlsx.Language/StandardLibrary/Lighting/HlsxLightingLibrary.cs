using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.Lighting;

public static class HlsxLightingLibrary
{
    const string Namespace = "Lighting";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        Function(
            "Lambert",
            "float3 Lighting.Lambert(float3 albedo, float3 normal, float3 lightDirection, float3 lightColor)",
            """
float3 _Lighting_Lambert(float3 albedo, float3 normal, float3 lightDirection, float3 lightColor)
{
    float noL = saturate(dot(normalize(normal), normalize(lightDirection)));
    return albedo * lightColor * (noL / 3.14159265);
}
""",
            Docs.Function(
                "Evaluates the direct diffuse Lambert contribution of a surface for one light.",
                range: "Linear RGB radiance contribution",
                equivalent: "albedo * lightColor * saturate(dot(N, L)) / PI",
                warning: "Inputs must use linear color. lightDirection points from the surface toward the light; ambient and visibility are separate.",
                example: "float3 diffuse = Lighting.Lambert(albedo, normal, toLight, lightColor);",
                facts:
                [
                    Docs.Info("Color space", "Linear RGB"),
                    Docs.Info("Light convention", "Direction toward the light, with intensity included in lightColor")
                ])),
        Function(
            "DirectPbr",
            "float3 Lighting.DirectPbr(float3 albedo, float metallic, float roughness, float3 normal, float3 viewDirection, float3 lightDirection, float3 lightColor)",
            """
float3 _Lighting_DirectPbr(float3 albedo, float metallic, float roughness, float3 normal, float3 viewDirection, float3 lightDirection, float3 lightColor)
{
    float3 n = normalize(normal);
    float3 v = normalize(viewDirection);
    float3 l = normalize(lightDirection);
    float3 h = normalize(v + l);
    float noL = saturate(dot(n, l));
    float noV = max(dot(n, v), 0.001);
    float noH = saturate(dot(n, h));
    float voH = saturate(dot(v, h));
    float metal = saturate(metallic);
    float r = clamp(roughness, 0.055, 1.0);
    float a = max(r * r, 0.045);
    float a2 = a * a;
    float denominator = noH * noH * (a2 - 1.0) + 1.0;
    float d = a2 / max(3.14159265 * denominator * denominator, 0.00001);
    float k = (r + 1.0) * (r + 1.0) / 8.0;
    float gV = noV / max(noV * (1.0 - k) + k, 0.00001);
    float gL = noL / max(noL * (1.0 - k) + k, 0.00001);
    float3 f0 = lerp(float3(0.04, 0.04, 0.04), albedo, metal);
    float3 f = f0 + (1.0 - f0) * pow(1.0 - voH, 5.0);
    float3 specular = d * (gV * gL) * f / max(4.0 * noV * noL, 0.0001);
    float3 diffuse = (1.0 - f) * (1.0 - metal) * albedo / 3.14159265;
    return (diffuse + specular) * noL * lightColor;
}
""",
            Docs.Function(
                "Evaluates one direct metallic-roughness GGX light contribution, including diffuse and specular BRDF terms.",
                range: "Linear RGB radiance contribution",
                equivalent: "(diffuseBRDF + GGXSpecularBRDF) * NoL * lightColor",
                warning: "Uses a Schlick-GGX masking approximation. Excludes ambient, IBL, occlusion, shadows, exposure, and tone mapping; the host must supply lighting and surface data.",
                example: "float3 direct = Lighting.DirectPbr(albedo, metallic, roughness, normal, viewDir, lightDir, lightColor);",
                facts:
                [
                    Docs.Info("Color space", "Linear RGB"),
                    Docs.Info("Roughness", "Perceptual roughness in 0..1"),
                    Docs.Info("Light convention", "Direction toward the light; lightColor includes intensity")
                ]))
    });

    static HlsxStandardLibrarySymbol Function(string name, string signature, string hlsl, HlsxDocumentation documentation) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, [signature], documentation, hlsl);
}
