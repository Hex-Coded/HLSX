using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.Color;
public static class HlsxColorLibrary
{
    const string Namespace = "Color";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Luminance", ["float Color.Luminance(float3 rgb)"], Docs.Function("Returns Rec.709 relative luminance.", equivalent: "dot(rgb, float3(0.2126, 0.7152, 0.0722))", warning: "The coefficients assume linear RGB. Convert sRGB first when physical luminance matters.", example: "float luma = Color.Luminance(rgb);"), """
float _Color_Luminance(float3 rgb)
{
    return dot(rgb, float3(0.2126, 0.7152, 0.0722));
}
"""),
        F("RgbToHsv", ["float3 Color.RgbToHsv(float3 rgb)"], Docs.Function("Converts RGB into hue, saturation, and value.", range: "Hue 0..1; saturation/value normally 0..1", equivalent: "Branchless RGB-to-HSV conversion.", warning: "The conventional model expects nonnegative RGB; HDR or negative components may leave the normal range.", example: "float3 hsv = Color.RgbToHsv(rgb);", facts: [Docs.Info("x", "Hue in turns"), Docs.Info("y", "Saturation"), Docs.Info("z", "Value")]), """
float3 _Color_RgbToHsv(float3 rgb)
{
    float4 k = float4(0.0, -0.3333333333333333, 0.6666666666666667, -1.0);
    float4 p = lerp(float4(rgb.bg, k.wz), float4(rgb.gb, k.xy), step(rgb.b, rgb.g));
    float4 q = lerp(float4(p.xyw, rgb.r), float4(rgb.r, p.yzx), step(p.x, rgb.r));
    float d = q.x - min(q.w, q.y);
    float e = 1e-10;
    return float3(abs(q.z + (q.w - q.y) * rcp(6.0 * d + e)), d * rcp(q.x + e), q.x);
}
"""),
        F("HsvToRgb", ["float3 Color.HsvToRgb(float3 hsv)"], Docs.Function("Converts hue, saturation, and value into RGB.", range: "RGB normally 0..1", equivalent: "Six-sector HSV conversion.", warning: "Saturation and value are not clamped; hue wraps automatically.", example: "float3 rgb = Color.HsvToRgb(hsv);", facts: [Docs.Info("hsv.x", "Hue in turns"), Docs.Info("hsv.y", "Saturation"), Docs.Info("hsv.z", "Value")]), """
float3 _Color_HsvToRgb(float3 hsv)
{
    float3 rgb = saturate(abs(frac(hsv.x + float3(0.0, 0.6666666666666667, 0.3333333333333333)) * 6.0 - 3.0) - 1.0);
    return hsv.z * lerp(float3(1.0, 1.0, 1.0), rgb, hsv.y);
}
"""),
        F("LinearToSrgb",
            ["float Color.LinearToSrgb(float value)", "float3 Color.LinearToSrgb(float3 value)"],
            Docs.Function("Encodes linear-light values into the sRGB transfer curve.", equivalent: "12.92*x below 0.0031308; 1.055*x^(1/2.4)-0.055 otherwise", warning: "This is a transfer-function conversion, not gamma 2.2. Negative values use the linear segment.", example: "float3 displayRgb = Color.LinearToSrgb(linearRgb);"),
            """
float _Color_LinearToSrgb(float value)
{
    float low = 12.92 * value;
    float high = 1.055 * pow(max(value, 0.0), 0.4166666666666667) - 0.055;
    return lerp(low, high, step(0.0031308, value));
}
float3 _Color_LinearToSrgb(float3 value)
{
    float3 low = 12.92 * value;
    float3 high = 1.055 * pow(max(value, 0.0), 0.4166666666666667) - 0.055;
    return lerp(low, high, step(float3(0.0031308, 0.0031308, 0.0031308), value));
}
"""),
        F("SrgbToLinear",
            ["float Color.SrgbToLinear(float value)", "float3 Color.SrgbToLinear(float3 value)"],
            Docs.Function("Decodes sRGB values into linear light.", equivalent: "x/12.92 below 0.04045; ((x+0.055)/1.055)^2.4 otherwise", warning: "Lighting, luminance, and physically meaningful blending should generally use linear values.", example: "float3 linearRgb = Color.SrgbToLinear(textureRgb);"),
            """
float _Color_SrgbToLinear(float value)
{
    float low = value * 0.07739938080495357;
    float high = pow(max((value + 0.055) * 0.9478672985781991, 0.0), 2.4);
    return lerp(low, high, step(0.04045, value));
}
float3 _Color_SrgbToLinear(float3 value)
{
    float3 low = value * 0.07739938080495357;
    float3 high = pow(max((value + 0.055) * 0.9478672985781991, 0.0), 2.4);
    return lerp(low, high, step(float3(0.04045, 0.04045, 0.04045), value));
}
"""),
        F("HueShift", ["float3 Color.HueShift(float3 rgb, float turns)"], Docs.Function("Rotates RGB hue while preserving HSV saturation and value.", equivalent: "RgbToHsv → add hue → HsvToRgb", warning: "HSV hue shifting is artistic rather than physically based and may behave unexpectedly for HDR colors.", example: "rgb = Color.HueShift(rgb, Time * 0.1);", facts: [Docs.Info("Turns", "1.0 is a full hue rotation")]), """
float3 _Color_HueShift(float3 rgb, float turns)
{
    float3 hsv = _Color_RgbToHsv(rgb);
    hsv.x = frac(hsv.x + turns);
    return _Color_HsvToRgb(hsv);
}
""", "Color.RgbToHsv", "Color.HsvToRgb"),
        F("AdjustSaturation", ["float3 Color.AdjustSaturation(float3 rgb, float amount)"], Docs.Function("Interpolates between luminance gray and the original color.", equivalent: "lerp(Luminance(rgb).xxx, rgb, amount)", warning: "Values above 1 oversaturate and values below 0 invert chroma; the result is not clamped.", example: "rgb = Color.AdjustSaturation(rgb, saturation);", facts: [Docs.Info("0", "Grayscale"), Docs.Info("1", "Unchanged")]), """
float3 _Color_AdjustSaturation(float3 rgb, float amount)
{
    float luminance = _Color_Luminance(rgb);
    return lerp(float3(luminance, luminance, luminance), rgb, amount);
}
""", "Color.Luminance"),
        F("AdjustContrast", ["float3 Color.AdjustContrast(float3 rgb, float amount)"], Docs.Function("Scales color distance from the 0.5 midpoint.", equivalent: "(rgb - 0.5) * amount + 0.5", warning: "The result is not clamped and can leave 0..1.", example: "rgb = Color.AdjustContrast(rgb, contrast);", facts: [Docs.Info("0", "Flat 0.5 gray"), Docs.Info("1", "Unchanged")]), """
float3 _Color_AdjustContrast(float3 rgb, float amount)
{
    return (rgb - 0.5) * amount + 0.5;
}
"""),
        F("AdjustExposure", ["float3 Color.AdjustExposure(float3 rgb, float stops)"], Docs.Function("Adjusts linear-light exposure in photographic stops.", equivalent: "rgb * exp2(stops)", warning: "Apply exposure in linear light; doing this directly to sRGB values gives incorrect brightness behavior.", example: "linearRgb = Color.AdjustExposure(linearRgb, 1.0);", facts: [Docs.Info("+1 stop", "Twice the light"), Docs.Info("-1 stop", "Half the light")]), """
float3 _Color_AdjustExposure(float3 rgb, float stops)
{
    return rgb * exp2(stops);
}
"""),
        F("Premultiply",
            ["float4 Color.Premultiply(float4 color)"],
            Docs.Function("Converts straight-alpha color into premultiplied-alpha form.", equivalent: "float4(color.rgb * color.a, color.a)", warning: "Do not premultiply a color that is already premultiplied.", example: "float4 premultiplied = Color.Premultiply(color);"),
            """
float4 _Color_Premultiply(float4 color)
{
    return float4(color.rgb * color.a, color.a);
}
"""),
        F("Unpremultiply",
            ["float4 Color.Unpremultiply(float4 color)"],
            Docs.Function("Converts premultiplied-alpha color into straight-alpha form.", equivalent: "rgb / alpha when alpha is nonzero", warning: "RGB becomes zero when alpha is too close to zero, avoiding infinities and undefined hidden color.", example: "float4 straight = Color.Unpremultiply(premultiplied);"),
            """
float4 _Color_Unpremultiply(float4 color)
{
    float validAlpha = 1.0 - step(abs(color.a), _Math_Epsilon);
    float safeAlpha = lerp(1.0, color.a, validAlpha);
    return float4(color.rgb * (validAlpha / safeAlpha), color.a);
}
""",
            "Math.Epsilon"),
        F("CompositeOver",
            ["float4 Color.CompositeOver(float4 foreground, float4 background)"],
            Docs.Function("Composites a straight-alpha foreground over a straight-alpha background and returns straight alpha.", equivalent: "Porter-Duff source-over compositing.", warning: "Inputs must use straight alpha. Premultiplied inputs should be unpremultiplied first.", example: "float4 combined = Color.CompositeOver(glow, baseColor);"),
            """
float4 _Color_CompositeOver(float4 foreground, float4 background)
{
    float inverseForegroundAlpha = 1.0 - foreground.a;
    float outputAlpha = foreground.a + background.a * inverseForegroundAlpha;
    float3 premultipliedRgb = foreground.rgb * foreground.a + background.rgb * background.a * inverseForegroundAlpha;
    return _Color_Unpremultiply(float4(premultipliedRgb, outputAlpha));
}
""",
            "Color.Unpremultiply"),
        F("CompositeUnder",
            ["float4 Color.CompositeUnder(float4 foreground, float4 background)"],
            Docs.Function("Places a straight-alpha foreground underneath a straight-alpha background.", equivalent: "Color.CompositeOver(background, foreground)", warning: "Inputs and output use straight alpha.", example: "float4 combined = Color.CompositeUnder(backdrop, overlay);"),
            """
float4 _Color_CompositeUnder(float4 foreground, float4 background)
{
    return _Color_CompositeOver(background, foreground);
}
""",
            "Color.CompositeOver")

    });
    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
