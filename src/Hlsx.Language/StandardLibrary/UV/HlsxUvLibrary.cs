using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.UV;
public static class HlsxUvLibrary
{
    const string Namespace = "UV";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Fit", ["float2 UV.Fit(float2 uv, float2 contentSize, float2 viewportSize)"], Docs.Function("Maps content into the viewport without cropping.", equivalent: "Centered aspect-ratio contain mapping.", warning: "Letterbox regions return UVs outside 0..1; sampler address mode decides what appears there.", example: "float2 imageUV = UV.Fit(uv, textureSize, Size);", facts: [Docs.Info("Input", "0..1 UV"), Docs.Info("Output", "Content UV")]), """
float2 _UV_Fit(float2 uv, float2 contentSize, float2 viewportSize)
{
    float contentAspect = max(abs(contentSize.x), _Math_Epsilon) * rcp(max(abs(contentSize.y), _Math_Epsilon));
    float viewportAspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 scale = float2(max(viewportAspect * rcp(contentAspect), 1.0), max(contentAspect * rcp(viewportAspect), 1.0));
    return (uv - 0.5) * scale + 0.5;
}
""", "Math.Epsilon"),
        F("Fill", ["float2 UV.Fill(float2 uv, float2 contentSize, float2 viewportSize)"], Docs.Function("Maps content to cover the viewport while preserving aspect ratio.", equivalent: "Centered aspect-ratio cover mapping.", warning: "Part of the content is cropped whenever its aspect ratio differs from the viewport.", example: "float2 imageUV = UV.Fill(uv, textureSize, Size);", facts: [Docs.Info("Input", "0..1 UV"), Docs.Info("Output", "Content UV")]), """
float2 _UV_Fill(float2 uv, float2 contentSize, float2 viewportSize)
{
    float contentAspect = max(abs(contentSize.x), _Math_Epsilon) * rcp(max(abs(contentSize.y), _Math_Epsilon));
    float viewportAspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 scale = float2(min(viewportAspect * rcp(contentAspect), 1.0), min(contentAspect * rcp(viewportAspect), 1.0));
    return (uv - 0.5) * scale + 0.5;
}
""", "Math.Epsilon"),
        F("ToPolar",
            ["float2 UV.ToPolar(float2 uv, float2 viewportSize)", "float2 UV.ToPolar(float2 uv, float2 viewportSize, float2 center)"],
            Docs.Function("Converts UV coordinates into angle and radius.", equivalent: "float2(atan2(p.y, p.x) / Math.Tau, length(p))", warning: "The angle seam lies on the negative X axis and jumps between -0.5 and 0.5 turns.", example: "float2 polar = UV.ToPolar(uv, Size);", facts: [Docs.Info("x", "Angle in turns, -0.5..0.5"), Docs.Info("y", "Aspect-corrected radius"), Docs.Info("Center", "0..1 UV")]),
            """
float2 _UV_ToPolar(float2 uv, float2 viewportSize, float2 center)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 p = uv - center;
    p.x *= aspect;
    return float2(atan2(p.y, p.x) * (_Math_InvPi * 0.5), length(p));
}
float2 _UV_ToPolar(float2 uv, float2 viewportSize)
{
    return _UV_ToPolar(uv, viewportSize, float2(0.5, 0.5));
}
""",
            "Math.Epsilon",
            "Math.InvPi"),
        F("FromPolar",
            ["float2 UV.FromPolar(float2 polar, float2 viewportSize)", "float2 UV.FromPolar(float2 polar, float2 viewportSize, float2 center)"],
            Docs.Function("Converts angle-and-radius coordinates back into UV space.", equivalent: "center + float2(cos(angle), sin(angle)) * radius", warning: "polar.x is measured in turns, not radians.", example: "uv = UV.FromPolar(polar, Size);", facts: [Docs.Info("polar.x", "Angle in turns"), Docs.Info("polar.y", "Aspect-corrected radius"), Docs.Info("Output", "0..1 UV space")]),
            """
float2 _UV_FromPolar(float2 polar, float2 viewportSize, float2 center)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float angle = polar.x * _Math_Tau;
    float s;
    float c;
    sincos(angle, s, c);
    float2 p = float2(c, s) * polar.y;
    p.x *= rcp(aspect);
    return p + center;
}
float2 _UV_FromPolar(float2 polar, float2 viewportSize)
{
    return _UV_FromPolar(polar, viewportSize, float2(0.5, 0.5));
}
""",
            "Math.Epsilon",
            "Math.Tau"),
        F("Center",
            ["float2 UV.Center(float2 uv, float2 viewportSize)"],
            Docs.Function(
                "Converts 0..1 UV coordinates into centered aspect-correct coordinates.",
                equivalent: "(uv - 0.5) with x multiplied by viewport aspect",
                warning: "The returned coordinates are centered around zero and are not texture UVs until transformed back.",
                example: "float2 centered = UV.Center(uv, Size);",
                facts:
                [
                    Docs.Info("Center", "float2(0, 0)"),
                    Docs.Info("Vertical range", "Normally -0.5 through 0.5")
                ]),
            """
float2 _UV_Center(float2 uv, float2 viewportSize)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 centered = uv - 0.5;
    centered.x *= aspect;
    return centered;
}
""",
            "Math.Epsilon"),
        F("Scale",
            [
                "float2 UV.Scale(float2 uv, float2 scale)",
                "float2 UV.Scale(float2 uv, float2 scale, float2 center)"
            ],
            Docs.Function(
                "Scales sampled UV space around the default or supplied center.",
                equivalent: "(uv - center) / scale + center",
                warning: "Near-zero scale components are raised to Math.Epsilon while preserving their sign.",
                example: "uv = UV.Scale(uv, float2(1.5, 1.5));",
                facts:
                [
                    Docs.Info("Scale above 1", "Zooms in"),
                    Docs.Info("Scale below 1", "Zooms out"),
                    Docs.Positive("Default center", "float2(0.5, 0.5)")
                ]),
            """
float _UV_SafeScaleComponent(float value)
{
    float direction = sign(value);
    direction += 1.0 - abs(direction);
    return direction * max(abs(value), _Math_Epsilon);
}
float2 _UV_Scale(float2 uv, float2 scale, float2 center)
{
    float2 safeScale = float2(_UV_SafeScaleComponent(scale.x), _UV_SafeScaleComponent(scale.y));
    return (uv - center) / safeScale + center;
}
float2 _UV_Scale(float2 uv, float2 scale)
{
    return _UV_Scale(uv, scale, float2(0.5, 0.5));
}
""",
            "Math.Epsilon"),
        F("Tile",
            ["float2 UV.Tile(float2 uv, float2 count)"],
            Docs.Function("Repeats UV coordinates by the supplied horizontal and vertical tile counts.", range: "0 inclusive to 1 exclusive per component", equivalent: "frac(uv * count)", warning: "A zero count collapses that axis to zero; negative counts reverse its direction.", example: "float2 tiled = UV.Tile(uv, float2(8.0, 4.0));"),
            """
float2 _UV_Tile(float2 uv, float2 count)
{
    return frac(uv * count);
}
"""),
        F("CellEdgeDistance",
            ["float UV.CellEdgeDistance(float2 cellUv)"],
            Docs.Function(
                "Returns the normalized distance to the nearest edge of a 0..1 cell.",
                range: "0 at any cell edge to 0.5 at the exact center",
                equivalent: "min(min(cellUv, 1 - cellUv).x, min(cellUv, 1 - cellUv).y)",
                warning: "Input is expected to be normalized within one cell, typically frac(gridCoord). Values outside 0..1 are not wrapped automatically.",
                example: "float edgeDistance = UV.CellEdgeDistance(frac(grid));",
                facts:
                [
                    Docs.Info("Input", "0..1 coordinates inside one cell"),
                    Docs.Info("Output", "Unsigned distance to the nearest cell edge"),
                    Docs.Positive("Common use", "Build signed cell-boundary distances for AA.Fill or AA.Stroke")
                ]),
            """
float _UV_CellEdgeDistance(float2 cellUv)
{
    float2 edgeDistances = min(cellUv, 1.0 - cellUv);
    return min(edgeDistances.x, edgeDistances.y);
}
"""),
        F("Mirror",
            ["float2 UV.Mirror(float2 uv)"],
            Docs.Function("Folds arbitrary UV coordinates into a mirrored 0..1 repeat.", range: "0 to 1 per component", equivalent: "A triangle-wave mirror repeat with period 2.", example: "float2 mirrored = UV.Mirror(uv * 4.0);"),
            """
float2 _UV_Mirror(float2 uv)
{
    return 1.0 - abs(frac(uv * 0.5) * 2.0 - 1.0);
}
"""),
        F("Pixelate",
            ["float2 UV.Pixelate(float2 uv, float2 resolution)"],
            Docs.Function(
                "Snaps UV coordinates to pixel-cell centers at the supplied virtual resolution.",
                equivalent: "(floor(uv * resolution) + 0.5) / resolution",
                warning: "Resolution components below 1 are raised to 1.",
                example: "float2 blockUv = UV.Pixelate(uv, float2(160.0, 90.0));",
                facts: [Docs.Info("Sampling point", "Center of each virtual pixel")]),
            """
float2 _UV_Pixelate(float2 uv, float2 resolution)
{
    float2 safeResolution = max(abs(resolution), 1.0);
    return (floor(uv * safeResolution) + 0.5) / safeResolution;
}
"""),

    });
    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
