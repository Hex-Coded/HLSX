using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.Blend;

public static class HlsxBlendLibrary
{
    const string Namespace = "Blend";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Add", "Adds both colors component by component.", "baseColor + blendColor", "float3 _Blend_Add(float3 baseColor, float3 blendColor)\n{\n    return baseColor + blendColor;\n}", warning: "The result is not clamped and may exceed 1."),
        F("Subtract", "Subtracts the blend color from the base color.", "baseColor - blendColor", "float3 _Blend_Subtract(float3 baseColor, float3 blendColor)\n{\n    return baseColor - blendColor;\n}", warning: "The result is not clamped and may become negative."),
        F("Multiply", "Multiplies both colors component by component.", "baseColor * blendColor", "float3 _Blend_Multiply(float3 baseColor, float3 blendColor)\n{\n    return baseColor * blendColor;\n}"),
        F("Divide", "Divides the base color by the blend color component by component.", "baseColor / blendColor", """
float3 _Blend_Divide(float3 baseColor, float3 blendColor)
{
    float3 valid = step(float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon), abs(blendColor));
    float3 safeBlend = lerp(float3(1.0, 1.0, 1.0), blendColor, valid);
    return baseColor * rcp(safeBlend) * valid;
}
""", "A near-zero blend component returns 0 instead of infinity or NaN.", "Math.Epsilon"),

        F("Darken", "Keeps the darker component from each color.", "min(baseColor, blendColor)", "float3 _Blend_Darken(float3 baseColor, float3 blendColor)\n{\n    return min(baseColor, blendColor);\n}"),
        F("Lighten", "Keeps the lighter component from each color.", "max(baseColor, blendColor)", "float3 _Blend_Lighten(float3 baseColor, float3 blendColor)\n{\n    return max(baseColor, blendColor);\n}"),
        F("Screen", "Brightens using the inverse of multiplied inverses.", "1 - (1 - baseColor) * (1 - blendColor)", "float3 _Blend_Screen(float3 baseColor, float3 blendColor)\n{\n    return 1.0 - (1.0 - baseColor) * (1.0 - blendColor);\n}"),

        F("Overlay", "Multiplies dark base regions and screens light base regions.", "Multiply below 0.5; Screen above 0.5.", """
float3 _Blend_Overlay(float3 baseColor, float3 blendColor)
{
    float3 dark = 2.0 * baseColor * blendColor;
    float3 light = 1.0 - 2.0 * (1.0 - baseColor) * (1.0 - blendColor);
    return lerp(dark, light, step(float3(0.5, 0.5, 0.5), baseColor));
}
"""),
        F("HardLight", "Applies Overlay using the blend color as the contrast selector.", "Multiply below 0.5; Screen above 0.5.", """
float3 _Blend_HardLight(float3 baseColor, float3 blendColor)
{
    float3 dark = 2.0 * baseColor * blendColor;
    float3 light = 1.0 - 2.0 * (1.0 - baseColor) * (1.0 - blendColor);
    return lerp(dark, light, step(float3(0.5, 0.5, 0.5), blendColor));
}
"""),
        F("SoftLight", "Applies a softer contrast adjustment than Overlay.", "W3C/PDF soft-light formula.", """
float3 _Blend_SoftLight(float3 baseColor, float3 blendColor)
{
    float3 polynomial = ((16.0 * baseColor - 12.0) * baseColor + 4.0) * baseColor;
    float3 root = sqrt(max(baseColor, 0.0));
    float3 d = lerp(polynomial, root, step(float3(0.25, 0.25, 0.25), baseColor));
    float3 dark = baseColor - (1.0 - 2.0 * blendColor) * baseColor * (1.0 - baseColor);
    float3 light = baseColor + (2.0 * blendColor - 1.0) * (d - baseColor);
    return lerp(dark, light, step(float3(0.5, 0.5, 0.5), blendColor));
}
""", "Designed for colors in 0..1; out-of-range inputs may produce nonstandard results."),

        F("ColorDodge", "Brightens the base color by dividing by the inverse blend color.", "min(1, baseColor / (1 - blendColor))", """
float3 _Blend_ColorDodge(float3 baseColor, float3 blendColor)
{
    float3 baseIsZero = 1.0 - step(float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon), abs(baseColor));
    float3 blendIsOne = step(float3(1.0 - _Math_Epsilon, 1.0 - _Math_Epsilon, 1.0 - _Math_Epsilon), blendColor);
    float3 divided = saturate(baseColor * rcp(max(1.0 - blendColor, float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon))));
    float3 result = lerp(divided, float3(1.0, 1.0, 1.0), blendIsOne);
    return lerp(result, float3(0.0, 0.0, 0.0), baseIsZero);
}
""", "The conventional mode is defined for 0..1 colors and saturates its result.", "Math.Epsilon"),

        F("ColorBurn", "Darkens the base color by dividing its inverse by the blend color.", "1 - min(1, (1 - baseColor) / blendColor)", """
float3 _Blend_ColorBurn(float3 baseColor, float3 blendColor)
{
    float3 baseIsOne = step(float3(1.0 - _Math_Epsilon, 1.0 - _Math_Epsilon, 1.0 - _Math_Epsilon), baseColor);
    float3 blendIsZero = 1.0 - step(float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon), abs(blendColor));
    float3 burned = 1.0 - saturate((1.0 - baseColor) * rcp(max(blendColor, float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon))));
    float3 result = lerp(burned, float3(1.0, 1.0, 1.0), baseIsOne);
    return lerp(result, float3(0.0, 0.0, 0.0), blendIsZero);
}
""", "The conventional mode is defined for 0..1 colors and saturates its result.", "Math.Epsilon"),

        F("LinearBurn", "Darkens by adding both colors and subtracting white.", "max(baseColor + blendColor - 1, 0)", "float3 _Blend_LinearBurn(float3 baseColor, float3 blendColor)\n{\n    return max(baseColor + blendColor - 1.0, 0.0);\n}"),
        F("Difference", "Returns the absolute component difference.", "abs(baseColor - blendColor)", "float3 _Blend_Difference(float3 baseColor, float3 blendColor)\n{\n    return abs(baseColor - blendColor);\n}"),
        F("Exclusion", "Creates a lower-contrast difference blend.", "baseColor + blendColor - 2 * baseColor * blendColor", "float3 _Blend_Exclusion(float3 baseColor, float3 blendColor)\n{\n    return baseColor + blendColor - 2.0 * baseColor * blendColor;\n}")
    });

    static HlsxStandardLibrarySymbol F(string name, string summary, string equivalent, string hlsl, string? warning = null, params string[] dependencies)
    {
        HlsxDocumentation documentation = Docs.Function(summary, equivalent: equivalent, warning: warning, example: "float3 result = Blend." + name + "(baseColor, blendColor);", facts: [Docs.Muted("Alpha", "Not modified; functions accept float3")]);
        return new HlsxStandardLibrarySymbol(Namespace, name, HlsxStandardLibrarySymbolKind.Function, ["float3 Blend." + name + "(float3 baseColor, float3 blendColor)"], documentation, hlsl, dependencies);
    }
}
