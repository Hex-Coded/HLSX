using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Hlsx.Language.ShaderLanguage;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.AA;

public static class HlsxAaLibrary
{
    const string Namespace = "AA";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        Function(
            "Fill",
            [
                new HlsxStandardLibraryOverload(
                    "float AA.Fill(float distance)",
                    """
float _AA_Fill(float distance)
{
    float edge = max(fwidth(distance), _Math_Epsilon);
    return 1.0 - smoothstep(-edge, edge, distance);
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives),
                new HlsxStandardLibraryOverload(
                    "float AA.Fill(float distance, float softness)",
                    """
float _AA_Fill(float distance, float softness)
{
    float edge = max(abs(softness), _Math_Epsilon);
    return 1.0 - smoothstep(-edge, edge, distance);
}
""")
            ],
            Docs.Function(
                "Converts a signed distance into an antialiased filled mask.",
                range: "0 to 1",
                equivalent: "1 - smoothstep(-softness, softness, distance)",
                warning: "The one-parameter overload derives softness from fwidth(distance), requires pixel-stage derivatives, and is not available from vertex-reachable code. Supply softness explicitly there.",
                example: "float mask = AA.Fill(distance);"),
            "Math.Epsilon"),
        Function(
            "Stroke",
            [
                new HlsxStandardLibraryOverload(
                    "float AA.Stroke(float distance, float width)",
                    """
float _AA_Stroke(float distance, float width)
{
    float halfWidth = abs(width) * 0.5;
    float edge = max(fwidth(distance), _Math_Epsilon);
    return 1.0 - smoothstep(halfWidth - edge, halfWidth + edge, abs(distance));
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives),
                new HlsxStandardLibraryOverload(
                    "float AA.Stroke(float distance, float width, float softness)",
                    """
float _AA_Stroke(float distance, float width, float softness)
{
    float halfWidth = abs(width) * 0.5;
    float edge = max(abs(softness), _Math_Epsilon);
    return 1.0 - smoothstep(halfWidth - edge, halfWidth + edge, abs(distance));
}
""")
            ],
            Docs.Function(
                "Creates an antialiased stroke centered on a signed-distance boundary.",
                range: "0 to 1",
                equivalent: "A soft band around abs(distance).",
                warning: "width is the full stroke width and is converted to a nonnegative half-width. The two-parameter overload derives softness from fwidth(distance), requires pixel-stage derivatives, and is not available from vertex-reachable code.",
                example: "float border = AA.Stroke(distance, 0.02);"),
            "Math.Epsilon"),
        Function(
            "Outline",
            [
                new HlsxStandardLibraryOverload(
                    "float AA.Outline(float distance, float width)",
                    """
float _AA_Outline(float distance, float width)
{
    float outlineWidth = abs(width);
    float edge = max(fwidth(distance), _Math_Epsilon);
    float outside = smoothstep(-edge, edge, distance);
    float outerEdge = 1.0 - smoothstep(outlineWidth - edge, outlineWidth + edge, distance);
    return saturate(outside * outerEdge);
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives),
                new HlsxStandardLibraryOverload(
                    "float AA.Outline(float distance, float width, float softness)",
                    """
float _AA_Outline(float distance, float width, float softness)
{
    float outlineWidth = abs(width);
    float edge = max(abs(softness), _Math_Epsilon);
    float outside = smoothstep(-edge, edge, distance);
    float outerEdge = 1.0 - smoothstep(outlineWidth - edge, outlineWidth + edge, distance);
    return saturate(outside * outerEdge);
}
""")
            ],
            Docs.Function(
                "Creates an antialiased outline immediately outside a signed-distance boundary.",
                range: "0 to 1",
                equivalent: "An outside-only soft band from distance 0 through width.",
                warning: "Negative width values are treated as their absolute value. The two-parameter overload derives softness from fwidth(distance), requires pixel-stage derivatives, and is not available from vertex-reachable code.",
                example: "float outline = AA.Outline(distance, 0.03);"),
            "Math.Epsilon"),
        Function(
            "Step",
            [
                new HlsxStandardLibraryOverload(
                    "float AA.Step(float edge, float value)",
                    """
float _AA_Step(float edge, float value)
{
    float delta = value - edge;
    float softness = max(fwidth(delta), _Math_Epsilon);
    return smoothstep(-softness, softness, delta);
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives),
                new HlsxStandardLibraryOverload(
                    "float AA.Step(float edge, float value, float softness)",
                    """
float _AA_Step(float edge, float value, float softness)
{
    float delta = value - edge;
    float edgeSoftness = max(abs(softness), _Math_Epsilon);
    return smoothstep(-edgeSoftness, edgeSoftness, delta);
}
""")
            ],
            Docs.Function(
                "Returns an antialiased version of HLSL step(edge, value).",
                range: "0 to 1",
                equivalent: "smoothstep around value - edge",
                warning: "The two-parameter overload derives softness from fwidth(value - edge), requires pixel-stage derivatives, and is not available from vertex-reachable code. Supply softness explicitly there.",
                example: "float mask = AA.Step(0.5, noise);"),
            "Math.Epsilon"),
        Function(
            "InnerOutline",
            [
                new HlsxStandardLibraryOverload(
                    "float AA.InnerOutline(float distance, float width)",
                    """
float _AA_InnerOutline(float distance, float width)
{
    float outlineWidth = abs(width);
    float edge = max(fwidth(distance), _Math_Epsilon);
    float inside = 1.0 - smoothstep(-edge, edge, distance);
    float innerEdge = smoothstep(-outlineWidth - edge, -outlineWidth + edge, distance);
    return saturate(inside * innerEdge);
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives),
                new HlsxStandardLibraryOverload(
                    "float AA.InnerOutline(float distance, float width, float softness)",
                    """
float _AA_InnerOutline(float distance, float width, float softness)
{
    float outlineWidth = abs(width);
    float edge = max(abs(softness), _Math_Epsilon);
    float inside = 1.0 - smoothstep(-edge, edge, distance);
    float innerEdge = smoothstep(-outlineWidth - edge, -outlineWidth + edge, distance);
    return saturate(inside * innerEdge);
}
""")
            ],
            Docs.Function(
                "Creates an antialiased outline immediately inside a signed-distance boundary.",
                range: "0 to 1",
                equivalent: "An inside-only soft band from distance -width through 0.",
                warning: "Negative width values are treated as their absolute value. The two-parameter overload derives softness from fwidth(distance), requires pixel-stage derivatives, and is not available from vertex-reachable code.",
                example: "float border = AA.InnerOutline(distance, 0.03);"),
            "Math.Epsilon"),
        Function(
            "Softness",
            [
                new HlsxStandardLibraryOverload(
                    "float AA.Softness(float value)",
                    """
float _AA_Softness(float value)
{
    return max(fwidth(value), _Math_Epsilon);
}
""",
                    HlsxShaderStageMask.Pixel,
                    HlsxShaderCapability.Derivatives)
            ],
            Docs.Function("Returns a safe pixel-sized derivative width for custom antialiasing math.", range: "Math.Epsilon or greater", equivalent: "max(fwidth(value), Math.Epsilon)", warning: "This helper requires pixel-stage derivatives and is not available from vertex-reachable code.", example: "float softness = AA.Softness(height);"),
            "Math.Epsilon")
    });

    static HlsxStandardLibrarySymbol Function(string name, IReadOnlyList<HlsxStandardLibraryOverload> overloads, HlsxDocumentation documentation, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, overloads, documentation, string.Join("\n", overloads.Select(overload => overload.Hlsl)), dependencies);
}
