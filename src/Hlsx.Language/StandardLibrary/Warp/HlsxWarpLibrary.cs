using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.Warp;

public static class HlsxWarpLibrary
{
    const string Namespace = "Warp";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("PerspectiveFloor",
            [
                "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth)",
                "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float horizon)",
                "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float2 vanishingPoint)",
                "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float horizon, bool foldAcrossHorizon)",
                "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float2 vanishingPoint, bool foldAcrossHorizon)"
            ],
            Docs.Function(
                "Projects UVs onto a receding perspective floor around a configurable horizon or vanishing point.",
                equivalent: "float2(offset.x, depth) / signedDistanceFromHorizon",
                warning: "The horizon is a mathematical singularity. The denominator is safely limited, but coordinates still grow rapidly near it.",
                example: "float2 floorUv = Warp.PerspectiveFloor(uv, Size, 1.0, 0.55, true);",
                facts:
                [
                    Docs.Positive("Default vanishing point", "float2(0.5, 0.5)"),
                    Docs.Info("Depth", "Scale along the receding axis"),
                    Docs.Info("foldAcrossHorizon = false", "Preserves the signed orientation of the two sides of the horizon"),
                    Docs.Info("foldAcrossHorizon = true", "Folds both sides into the same orientation so scrolling/travel can move the same way across the horizon")
                ]),
            """
float2 _Warp_PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float2 vanishingPoint, bool foldAcrossHorizon)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 offset = uv - vanishingPoint;
    offset.x *= aspect;
    float signY = step(0.0, offset.y) * 2.0 - 1.0;
    float sideSign = lerp(signY, 1.0, float(foldAcrossHorizon));
    float safeY = sideSign * max(abs(offset.y), _Math_Epsilon);
    return float2(offset.x, depth) * rcp(safeY);
}
float2 _Warp_PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float horizon, bool foldAcrossHorizon)
{
    return _Warp_PerspectiveFloor(uv, viewportSize, depth, float2(0.5, horizon), foldAcrossHorizon);
}
float2 _Warp_PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float2 vanishingPoint)
{
    return _Warp_PerspectiveFloor(uv, viewportSize, depth, vanishingPoint, false);
}
float2 _Warp_PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float horizon)
{
    return _Warp_PerspectiveFloor(uv, viewportSize, depth, float2(0.5, horizon), false);
}
float2 _Warp_PerspectiveFloor(float2 uv, float2 viewportSize, float depth)
{
    return _Warp_PerspectiveFloor(uv, viewportSize, depth, float2(0.5, 0.5), false);
}
""",
            "Math.Epsilon"),
        F("Tunnel",
            [
                "float2 Warp.Tunnel(float2 uv, float2 viewportSize, float depth, float wraps)",
                "float2 Warp.Tunnel(float2 uv, float2 viewportSize, float depth, float wraps, float2 center)"
            ],
            Docs.Function(
                "Maps flat UVs into a wrapped infinite tunnel.",
                equivalent: "float2(depth / length(offset), atan2(offset.y, offset.x) / Math.Tau * wraps)",
                warning: "The tunnel center is singular; radius is limited to Math.Epsilon, so the center still produces very large depth coordinates.",
                example: "float2 tunnelUv = Warp.Tunnel(uv, Size, Time * speed, 4.0, Mouse.UV);",
                facts:
                [
                    Docs.Info("x", "Reciprocal radial depth"),
                    Docs.Info("y", "Angular texture coordinate"),
                    Docs.Info("Wraps", "Repeats around one full revolution"),
                    Docs.Positive("Default center", "float2(0.5, 0.5)")
                ]),
            """
float2 _Warp_Tunnel(float2 uv, float2 viewportSize, float depth, float wraps, float2 center)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 offset = uv - center;
    offset.x *= aspect;
    float radius = max(length(offset), _Math_Epsilon);
    float angleTurns = atan2(offset.y, offset.x) * (_Math_InvPi * 0.5);
    return float2(depth * rcp(radius), angleTurns * wraps);
}
float2 _Warp_Tunnel(float2 uv, float2 viewportSize, float depth, float wraps)
{
    return _Warp_Tunnel(uv, viewportSize, depth, wraps, float2(0.5, 0.5));
}
""",
            "Math.Epsilon",
            "Math.InvPi"),
        F("Twirl",
            [
                "float2 Warp.Twirl(float2 uv, float2 viewportSize, float strength, float radius)",
                "float2 Warp.Twirl(float2 uv, float2 viewportSize, float strength, float radius, float2 center)"
            ],
            Docs.Function(
                "Twists UVs around a center with a smooth radial falloff.",
                equivalent: "Rotate the centered UV by strength * falloff.",
                warning: "strength is measured in turns, not radians. A radius near zero affects only the exact center.",
                example: "uv = Warp.Twirl(uv, Size, 0.25, 0.4, Mouse.UV);",
                facts:
                [
                    Docs.Info("Strength", "Turns at the center"),
                    Docs.Info("Radius", "Aspect-corrected UV distance"),
                    Docs.Positive("Default center", "float2(0.5, 0.5)")
                ]),
            """
float2 _Warp_Twirl(float2 uv, float2 viewportSize, float strength, float radius, float2 center)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 offset = uv - center;
    offset.x *= aspect;
    float safeRadius = max(abs(radius), _Math_Epsilon);
    float falloff = saturate(1.0 - length(offset) * rcp(safeRadius));
    falloff = falloff * falloff * (3.0 - 2.0 * falloff);
    offset = _Math_Rotate(offset, strength * _Math_Tau * falloff);
    offset.x *= rcp(aspect);
    return offset + center;
}
float2 _Warp_Twirl(float2 uv, float2 viewportSize, float strength, float radius)
{
    return _Warp_Twirl(uv, viewportSize, strength, radius, float2(0.5, 0.5));
}
""",
            "Math.Epsilon",
            "Math.Rotate",
            "Math.Tau"),
        F("LensDistort",
            [
                "float2 Warp.LensDistort(float2 uv, float2 viewportSize, float strength)",
                "float2 Warp.LensDistort(float2 uv, float2 viewportSize, float strength, float2 center)"
            ],
            Docs.Function(
                "Applies radial lens distortion around a center.",
                equivalent: "offset *= 1 + strength * dot(offset, offset)",
                warning: "Large negative strength can cross zero and invert the mapping; this is left unclamped for creative use.",
                example: "uv = Warp.LensDistort(uv, Size, strength, Mouse.UV);",
                facts:
                [
                    Docs.Info("Positive", "Expands sampled radius"),
                    Docs.Info("Negative", "Contracts sampled radius"),
                    Docs.Positive("Default center", "float2(0.5, 0.5)")
                ]),
            """
float2 _Warp_LensDistort(float2 uv, float2 viewportSize, float strength, float2 center)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 offset = uv - center;
    offset.x *= aspect;
    offset *= 1.0 + strength * dot(offset, offset);
    offset.x *= rcp(aspect);
    return offset + center;
}
float2 _Warp_LensDistort(float2 uv, float2 viewportSize, float strength)
{
    return _Warp_LensDistort(uv, viewportSize, strength, float2(0.5, 0.5));
}
""",
            "Math.Epsilon"),
        F("Kaleidoscope",
            [
                "float2 Warp.Kaleidoscope(float2 uv, float2 viewportSize, uint segments)",
                "float2 Warp.Kaleidoscope(float2 uv, float2 viewportSize, uint segments, float2 center)",
                "float2 Warp.Kaleidoscope(float2 uv, float2 viewportSize, uint segments, float2 center, float rotationTurns)"
            ],
            Docs.Function(
                "Folds aspect-correct UV space into repeated mirrored angular segments around a configurable center and orientation.",
                equivalent: "Polar angle folded into one mirrored segment.",
                warning: "The segment count is clamped to at least 1; returned UVs may leave 0..1 near the corners.",
                example: "uv = Warp.Kaleidoscope(uv, Size, 8u, Mouse.UV, Time * 0.05);",
                facts:
                [
                    Docs.Info("Segments", "Mirrored angular sections around one full revolution"),
                    Docs.Info("Rotation", "Turns around the center"),
                    Docs.Positive("Default center", "float2(0.5, 0.5)"),
                    Docs.Positive("Default rotation", "0 turns")
                ]),
            """
float2 _Warp_Kaleidoscope(float2 uv, float2 viewportSize, uint segments, float2 center, float rotationTurns)
{
    float aspect = max(abs(viewportSize.x), _Math_Epsilon) * rcp(max(abs(viewportSize.y), _Math_Epsilon));
    float2 centered = uv - center;
    centered.x *= aspect;
    float radius = length(centered);
    float rotationRadians = rotationTurns * _Math_Tau;
    float angle = atan2(centered.y, centered.x) - rotationRadians;
    float segmentAngle = _Math_Tau / float(max(segments, 1u));
    float foldedAngle = abs(frac(angle / segmentAngle + 0.5) * segmentAngle - 0.5 * segmentAngle) + rotationRadians;
    float sineValue;
    float cosineValue;
    sincos(foldedAngle, sineValue, cosineValue);
    float2 result = float2(cosineValue, sineValue) * radius;
    result.x *= rcp(aspect);
    return result + center;
}
float2 _Warp_Kaleidoscope(float2 uv, float2 viewportSize, uint segments, float2 center)
{
    return _Warp_Kaleidoscope(uv, viewportSize, segments, center, 0.0);
}
float2 _Warp_Kaleidoscope(float2 uv, float2 viewportSize, uint segments)
{
    return _Warp_Kaleidoscope(uv, viewportSize, segments, float2(0.5, 0.5), 0.0);
}
""",
            "Math.Epsilon",
            "Math.Tau")
    });

    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
