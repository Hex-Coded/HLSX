using System.Text.RegularExpressions;
using Hlsx.Language.AutoParams;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxStandardLibraryApiContractTests
{
    static readonly string[] ExpectedNamespaces =
    [
        "AA",
        "Blend",
        "Color",
        "Ease",
        "Lighting",
        "Math",
        "Math3D",
        "Noise",
        "Normal",
        "Rand",
        "Raymarch3D",
        "Shapes",
        "Shapes3D",
        "UV",
        "Warp",
        "Wave"
    ];

    static readonly IReadOnlyDictionary<string, string[]> ExpectedSignatures = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["Math.Pi"] =
        [
            "float Math.Pi",
        ],
        ["Math.Tau"] =
        [
            "float Math.Tau",
        ],
        ["Math.HalfPi"] =
        [
            "float Math.HalfPi",
        ],
        ["Math.QuarterPi"] =
        [
            "float Math.QuarterPi",
        ],
        ["Math.InvPi"] =
        [
            "float Math.InvPi",
        ],
        ["Math.Deg2Rad"] =
        [
            "float Math.Deg2Rad",
        ],
        ["Math.Rad2Deg"] =
        [
            "float Math.Rad2Deg",
        ],
        ["Math.E"] =
        [
            "float Math.E",
        ],
        ["Math.Phi"] =
        [
            "float Math.Phi",
        ],
        ["Math.Epsilon"] =
        [
            "float Math.Epsilon",
        ],
        ["Math.InverseLerp"] =
        [
            "float Math.InverseLerp(float a, float b, float x)",
        ],
        ["Math.Remap"] =
        [
            "float Math.Remap(float x, float inMin, float inMax, float outMin, float outMax)",
        ],
        ["Math.RemapClamped"] =
        [
            "float Math.RemapClamped(float x, float inMin, float inMax, float outMin, float outMax)",
        ],
        ["Math.Repeat"] =
        [
            "float Math.Repeat(float x, float length)",
        ],
        ["Math.PingPong"] =
        [
            "float Math.PingPong(float x, float length)",
        ],
        ["Math.SafeDiv"] =
        [
            "float Math.SafeDiv(float a, float b)",
            "float Math.SafeDiv(float a, float b, float fallback)",
            "float2 Math.SafeDiv(float2 a, float2 b)",
            "float2 Math.SafeDiv(float2 a, float2 b, float2 fallback)",
            "float3 Math.SafeDiv(float3 a, float3 b)",
            "float3 Math.SafeDiv(float3 a, float3 b, float3 fallback)",
            "float4 Math.SafeDiv(float4 a, float4 b)",
            "float4 Math.SafeDiv(float4 a, float4 b, float4 fallback)",
        ],
        ["Math.SafeNormalize"] =
        [
            "float2 Math.SafeNormalize(float2 value)",
            "float3 Math.SafeNormalize(float3 value)",
            "float4 Math.SafeNormalize(float4 value)",
            "float2 Math.SafeNormalize(float2 value, float2 fallback)",
            "float3 Math.SafeNormalize(float3 value, float3 fallback)",
            "float4 Math.SafeNormalize(float4 value, float4 fallback)",
        ],
        ["Math.AlmostZero"] =
        [
            "bool Math.AlmostZero(float value)",
            "bool Math.AlmostZero(float value, float tolerance)",
        ],
        ["Math.AlmostEqual"] =
        [
            "bool Math.AlmostEqual(float a, float b)",
            "bool Math.AlmostEqual(float a, float b, float tolerance)",
        ],
        ["Math.Rotate"] =
        [
            "float2 Math.Rotate(float2 value, float angle)",
            "float2 Math.Rotate(float2 value, float angle, float2 center)",
        ],
        ["Math.Band"] =
        [
            "float Math.Band(float x, float center, float halfWidth, float softness)",
        ],
        ["Math.Pulse"] =
        [
            "float Math.Pulse(float x, float start, float end, float softness)",
        ],
        ["Math.IsEven"] =
        [
            "bool Math.IsEven(int value)",
            "bool Math.IsEven(uint value)",
            "bool Math.IsEven(float value)",
        ],
        ["Math.IsOdd"] =
        [
            "bool Math.IsOdd(int value)",
            "bool Math.IsOdd(uint value)",
            "bool Math.IsOdd(float value)",
        ],
        ["Math.IsPowerOfTwo"] =
        [
            "bool Math.IsPowerOfTwo(uint value)",
        ],
        ["Math.NextPowerOfTwo"] =
        [
            "uint Math.NextPowerOfTwo(uint value)",
        ],
        ["Math.WrapIndex"] =
        [
            "int Math.WrapIndex(int index, int count)",
        ],
        ["Math.Snap"] =
        [
            "float Math.Snap(float value, float stepSize)",
            "float2 Math.Snap(float2 value, float stepSize)",
            "float3 Math.Snap(float3 value, float stepSize)",
            "float4 Math.Snap(float4 value, float stepSize)",
        ],
        ["Math.SignedPow"] =
        [
            "float Math.SignedPow(float value, float power)",
        ],
        ["Math3D.RotateX"] =
        [
            "float3 Math3D.RotateX(float3 value, float angle)",
        ],
        ["Math3D.RotateY"] =
        [
            "float3 Math3D.RotateY(float3 value, float angle)",
        ],
        ["Math3D.RotateZ"] =
        [
            "float3 Math3D.RotateZ(float3 value, float angle)",
        ],
        ["Math3D.Rotate"] =
        [
            "float3 Math3D.Rotate(float3 value, float3 angles)",
            "float3 Math3D.Rotate(float3 value, float3 angles, float3 center)",
        ],
        ["Math3D.RotateAround"] =
        [
            "float3 Math3D.RotateAround(float3 value, float3 axis, float angle)",
            "float3 Math3D.RotateAround(float3 value, float3 axis, float angle, float3 center)",
        ],
        ["Math3D.OrthographicRayDirection"] =
        [
            "float3 Math3D.OrthographicRayDirection(float3 cameraPosition, float3 cameraTarget)",
        ],
        ["Math3D.OrthographicRayOrigin"] =
        [
            "float3 Math3D.OrthographicRayOrigin(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalSpan)",
            "float3 Math3D.OrthographicRayOrigin(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalSpan, float3 worldUp)",
        ],
        ["Math3D.Repeat"] =
        [
            "float3 Math3D.Repeat(float3 value, float3 cellSize)",
        ],
        ["Math3D.RepeatLimited"] =
        [
            "float3 Math3D.RepeatLimited(float3 value, float3 cellSize, int3 cellCount)",
        ],
        ["Math3D.PerspectiveRayDirection"] =
        [
            "float3 Math3D.PerspectiveRayDirection(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalFovRadians)",
            "float3 Math3D.PerspectiveRayDirection(float2 pixelPosition, float2 viewportSize, float3 cameraPosition, float3 cameraTarget, float verticalFovRadians, float3 worldUp)",
        ],
        ["Ease.SmootherStep"] =
        [
            "float Ease.SmootherStep(float t)",
        ],
        ["Ease.InQuad"] =
        [
            "float Ease.InQuad(float t)",
        ],
        ["Ease.OutQuad"] =
        [
            "float Ease.OutQuad(float t)",
        ],
        ["Ease.InOutQuad"] =
        [
            "float Ease.InOutQuad(float t)",
        ],
        ["Ease.InCubic"] =
        [
            "float Ease.InCubic(float t)",
        ],
        ["Ease.OutCubic"] =
        [
            "float Ease.OutCubic(float t)",
        ],
        ["Ease.InOutCubic"] =
        [
            "float Ease.InOutCubic(float t)",
        ],
        ["Ease.InSine"] =
        [
            "float Ease.InSine(float t)",
        ],
        ["Ease.OutSine"] =
        [
            "float Ease.OutSine(float t)",
        ],
        ["Ease.InOutSine"] =
        [
            "float Ease.InOutSine(float t)",
        ],
        ["Ease.InBack"] =
        [
            "float Ease.InBack(float t)",
        ],
        ["Ease.OutBack"] =
        [
            "float Ease.OutBack(float t)",
        ],
        ["Ease.InOutBack"] =
        [
            "float Ease.InOutBack(float t)",
        ],
        ["Ease.InQuart"] =
        [
            "float Ease.InQuart(float t)",
        ],
        ["Ease.OutQuart"] =
        [
            "float Ease.OutQuart(float t)",
        ],
        ["Ease.InOutQuart"] =
        [
            "float Ease.InOutQuart(float t)",
        ],
        ["Ease.InQuint"] =
        [
            "float Ease.InQuint(float t)",
        ],
        ["Ease.OutQuint"] =
        [
            "float Ease.OutQuint(float t)",
        ],
        ["Ease.InOutQuint"] =
        [
            "float Ease.InOutQuint(float t)",
        ],
        ["Ease.InExpo"] =
        [
            "float Ease.InExpo(float t)",
        ],
        ["Ease.OutExpo"] =
        [
            "float Ease.OutExpo(float t)",
        ],
        ["Ease.InOutExpo"] =
        [
            "float Ease.InOutExpo(float t)",
        ],
        ["Ease.InCirc"] =
        [
            "float Ease.InCirc(float t)",
        ],
        ["Ease.OutCirc"] =
        [
            "float Ease.OutCirc(float t)",
        ],
        ["Ease.InOutCirc"] =
        [
            "float Ease.InOutCirc(float t)",
        ],
        ["Ease.InElastic"] =
        [
            "float Ease.InElastic(float t)",
        ],
        ["Ease.OutElastic"] =
        [
            "float Ease.OutElastic(float t)",
        ],
        ["Ease.InOutElastic"] =
        [
            "float Ease.InOutElastic(float t)",
        ],
        ["Ease.OutBounce"] =
        [
            "float Ease.OutBounce(float t)",
        ],
        ["Ease.InBounce"] =
        [
            "float Ease.InBounce(float t)",
        ],
        ["Ease.InOutBounce"] =
        [
            "float Ease.InOutBounce(float t)",
        ],
        ["Wave.Sine"] =
        [
            "float Wave.Sine(float phase)",
        ],
        ["Wave.Sine01"] =
        [
            "float Wave.Sine01(float phase)",
        ],
        ["Wave.Triangle"] =
        [
            "float Wave.Triangle(float phase)",
        ],
        ["Wave.Triangle01"] =
        [
            "float Wave.Triangle01(float phase)",
        ],
        ["Wave.Saw"] =
        [
            "float Wave.Saw(float phase)",
        ],
        ["Wave.Saw01"] =
        [
            "float Wave.Saw01(float phase)",
        ],
        ["Wave.Square"] =
        [
            "float Wave.Square(float phase)",
            "float Wave.Square(float phase, float dutyCycle)",
        ],
        ["Wave.Square01"] =
        [
            "float Wave.Square01(float phase)",
            "float Wave.Square01(float phase, float dutyCycle)",
        ],
        ["UV.Fit"] =
        [
            "float2 UV.Fit(float2 uv, float2 contentSize, float2 viewportSize)",
        ],
        ["UV.Fill"] =
        [
            "float2 UV.Fill(float2 uv, float2 contentSize, float2 viewportSize)",
        ],
        ["UV.ToPolar"] =
        [
            "float2 UV.ToPolar(float2 uv, float2 viewportSize)",
            "float2 UV.ToPolar(float2 uv, float2 viewportSize, float2 center)",
        ],
        ["UV.FromPolar"] =
        [
            "float2 UV.FromPolar(float2 polar, float2 viewportSize)",
            "float2 UV.FromPolar(float2 polar, float2 viewportSize, float2 center)",
        ],
        ["UV.Center"] =
        [
            "float2 UV.Center(float2 uv, float2 viewportSize)",
        ],
        ["UV.Scale"] =
        [
            "float2 UV.Scale(float2 uv, float2 scale)",
            "float2 UV.Scale(float2 uv, float2 scale, float2 center)",
        ],
        ["UV.Tile"] =
        [
            "float2 UV.Tile(float2 uv, float2 count)",
        ],
        ["UV.CellEdgeDistance"] =
        [
            "float UV.CellEdgeDistance(float2 cellUv)",
        ],
        ["UV.Mirror"] =
        [
            "float2 UV.Mirror(float2 uv)",
        ],
        ["UV.Pixelate"] =
        [
            "float2 UV.Pixelate(float2 uv, float2 resolution)",
        ],
        ["Warp.PerspectiveFloor"] =
        [
            "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth)",
            "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float horizon)",
            "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float2 vanishingPoint)",
            "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float horizon, bool foldAcrossHorizon)",
            "float2 Warp.PerspectiveFloor(float2 uv, float2 viewportSize, float depth, float2 vanishingPoint, bool foldAcrossHorizon)",
        ],
        ["Warp.Tunnel"] =
        [
            "float2 Warp.Tunnel(float2 uv, float2 viewportSize, float depth, float wraps)",
            "float2 Warp.Tunnel(float2 uv, float2 viewportSize, float depth, float wraps, float2 center)",
        ],
        ["Warp.Twirl"] =
        [
            "float2 Warp.Twirl(float2 uv, float2 viewportSize, float strength, float radius)",
            "float2 Warp.Twirl(float2 uv, float2 viewportSize, float strength, float radius, float2 center)",
        ],
        ["Warp.LensDistort"] =
        [
            "float2 Warp.LensDistort(float2 uv, float2 viewportSize, float strength)",
            "float2 Warp.LensDistort(float2 uv, float2 viewportSize, float strength, float2 center)",
        ],
        ["Warp.Kaleidoscope"] =
        [
            "float2 Warp.Kaleidoscope(float2 uv, float2 viewportSize, uint segments)",
            "float2 Warp.Kaleidoscope(float2 uv, float2 viewportSize, uint segments, float2 center)",
            "float2 Warp.Kaleidoscope(float2 uv, float2 viewportSize, uint segments, float2 center, float rotationTurns)",
        ],
        ["Blend.Add"] =
        [
            "float3 Blend.Add(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Subtract"] =
        [
            "float3 Blend.Subtract(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Multiply"] =
        [
            "float3 Blend.Multiply(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Divide"] =
        [
            "float3 Blend.Divide(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Darken"] =
        [
            "float3 Blend.Darken(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Lighten"] =
        [
            "float3 Blend.Lighten(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Screen"] =
        [
            "float3 Blend.Screen(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Overlay"] =
        [
            "float3 Blend.Overlay(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.HardLight"] =
        [
            "float3 Blend.HardLight(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.SoftLight"] =
        [
            "float3 Blend.SoftLight(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.ColorDodge"] =
        [
            "float3 Blend.ColorDodge(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.ColorBurn"] =
        [
            "float3 Blend.ColorBurn(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.LinearBurn"] =
        [
            "float3 Blend.LinearBurn(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Difference"] =
        [
            "float3 Blend.Difference(float3 baseColor, float3 blendColor)",
        ],
        ["Blend.Exclusion"] =
        [
            "float3 Blend.Exclusion(float3 baseColor, float3 blendColor)",
        ],
        ["Color.Luminance"] =
        [
            "float Color.Luminance(float3 rgb)",
        ],
        ["Color.RgbToHsv"] =
        [
            "float3 Color.RgbToHsv(float3 rgb)",
        ],
        ["Color.HsvToRgb"] =
        [
            "float3 Color.HsvToRgb(float3 hsv)",
        ],
        ["Color.LinearToSrgb"] =
        [
            "float Color.LinearToSrgb(float value)",
            "float3 Color.LinearToSrgb(float3 value)",
        ],
        ["Color.SrgbToLinear"] =
        [
            "float Color.SrgbToLinear(float value)",
            "float3 Color.SrgbToLinear(float3 value)",
        ],
        ["Color.HueShift"] =
        [
            "float3 Color.HueShift(float3 rgb, float turns)",
        ],
        ["Color.AdjustSaturation"] =
        [
            "float3 Color.AdjustSaturation(float3 rgb, float amount)",
        ],
        ["Color.AdjustContrast"] =
        [
            "float3 Color.AdjustContrast(float3 rgb, float amount)",
        ],
        ["Color.AdjustExposure"] =
        [
            "float3 Color.AdjustExposure(float3 rgb, float stops)",
        ],
        ["Color.Premultiply"] =
        [
            "float4 Color.Premultiply(float4 color)",
        ],
        ["Color.Unpremultiply"] =
        [
            "float4 Color.Unpremultiply(float4 color)",
        ],
        ["Color.CompositeOver"] =
        [
            "float4 Color.CompositeOver(float4 foreground, float4 background)",
        ],
        ["Color.CompositeUnder"] =
        [
            "float4 Color.CompositeUnder(float4 foreground, float4 background)",
        ],
        ["Rand.Pcg"] =
        [
            "uint Rand.Pcg(uint value)",
            "uint2 Rand.Pcg(uint2 value)",
            "uint3 Rand.Pcg(uint3 value)",
        ],
        ["Rand.Hash"] =
        [
            "float Rand.Hash(float seed)",
            "float Rand.Hash(float2 seed)",
            "float Rand.Hash(float3 seed)",
        ],
        ["Rand.Hash2"] =
        [
            "float2 Rand.Hash2(float2 seed)",
        ],
        ["Rand.Hash3"] =
        [
            "float3 Rand.Hash3(float3 seed)",
        ],
        ["Rand.Range"] =
        [
            "float Rand.Range(float seed, float minValue, float maxValue)",
        ],
        ["Rand.Direction2"] =
        [
            "float2 Rand.Direction2(float seed)",
        ],
        ["Rand.Direction3"] =
        [
            "float3 Rand.Direction3(float2 seed)",
        ],
        ["Rand.InUnitDisk"] =
        [
            "float2 Rand.InUnitDisk(float2 seed)",
        ],
        ["Rand.InUnitSphere"] =
        [
            "float3 Rand.InUnitSphere(float3 seed)",
        ],
        ["Rand.Gaussian"] =
        [
            "float Rand.Gaussian(float2 seed)",
        ],
        ["Rand.Gaussian2"] =
        [
            "float2 Rand.Gaussian2(float2 seed)",
        ],
        ["Rand.Dither"] =
        [
            "float Rand.Dither(float2 pixelPosition)",
        ],
        ["Noise.Value"] =
        [
            "float Noise.Value(float2 value)",
        ],
        ["Noise.Perlin"] =
        [
            "float Noise.Perlin(float2 value)",
        ],
        ["Noise.Simplex"] =
        [
            "float Noise.Simplex(float2 value)",
            "float Noise.Simplex(float3 value)",
        ],
        ["Noise.Fbm"] =
        [
            "float Noise.Fbm(float2 value)",
            "float Noise.Fbm(float3 value)",
            "float Noise.Fbm(float2 value, int octaves, float lacunarity, float gain)",
            "float Noise.Fbm(float3 value, int octaves, float lacunarity, float gain)",
        ],
        ["Noise.Turbulence"] =
        [
            "float Noise.Turbulence(float2 value)",
            "float Noise.Turbulence(float3 value)",
            "float Noise.Turbulence(float2 value, int octaves, float lacunarity, float gain)",
            "float Noise.Turbulence(float3 value, int octaves, float lacunarity, float gain)",
        ],
        ["Noise.Ridged"] =
        [
            "float Noise.Ridged(float2 value)",
            "float Noise.Ridged(float3 value)",
            "float Noise.Ridged(float2 value, int octaves, float lacunarity, float gain)",
            "float Noise.Ridged(float3 value, int octaves, float lacunarity, float gain)",
        ],
        ["Noise.DomainWarp"] =
        [
            "float2 Noise.DomainWarp(float2 value, float strength)",
            "float2 Noise.DomainWarp(float2 value, float strength, int octaves)",
        ],
        ["Noise.Worley"] =
        [
            "float Noise.Worley(float2 value)",
        ],
        ["Noise.WorleyInfo"] =
        [
            "WorleyResult Noise.WorleyInfo(float2 value)",
        ],
        ["Noise.Curl"] =
        [
            "float2 Noise.Curl(float2 value)",
            "float3 Noise.Curl(float3 value)",
        ],
        ["Normal.FromHeight"] =
        [
            "float3 Normal.FromHeight(float height)",
            "float3 Normal.FromHeight(float height, float strength)",
        ],
        ["Normal.FromTangentMap"] =
        [
            "float3 Normal.FromTangentMap(float3 sampledNormal, float3 worldNormal, float4 worldTangent)",
        ],
        ["Lighting.Lambert"] =
        [
            "float3 Lighting.Lambert(float3 albedo, float3 normal, float3 lightDirection, float3 lightColor)",
        ],
        ["Lighting.DirectPbr"] =
        [
            "float3 Lighting.DirectPbr(float3 albedo, float metallic, float roughness, float3 normal, float3 viewDirection, float3 lightDirection, float3 lightColor)",
        ],
        ["Shapes.Circle"] =
        [
            "float Shapes.Circle(float2 value, float radius)",
        ],
        ["Shapes.Ellipse"] =
        [
            "float Shapes.Ellipse(float2 value, float2 radius)",
        ],
        ["Shapes.Box"] =
        [
            "float Shapes.Box(float2 value, float2 halfSize)",
        ],
        ["Shapes.RoundedBox"] =
        [
            "float Shapes.RoundedBox(float2 value, float2 halfSize, float radius)",
        ],
        ["Shapes.Segment"] =
        [
            "float Shapes.Segment(float2 value, float2 segmentStart, float2 segmentEnd)",
        ],
        ["Shapes.Capsule"] =
        [
            "float Shapes.Capsule(float2 value, float2 segmentStart, float2 segmentEnd, float radius)",
        ],
        ["Shapes.Hexagon"] =
        [
            "float Shapes.Hexagon(float2 value, float radius)",
        ],
        ["Shapes.Triangle"] =
        [
            "float Shapes.Triangle(float2 value, float2 vertexA, float2 vertexB, float2 vertexC)",
        ],
        ["Shapes.EquilateralTriangle"] =
        [
            "float Shapes.EquilateralTriangle(float2 value, float radius)",
        ],
        ["Shapes.Heart"] =
        [
            "float Shapes.Heart(float2 value, float size)",
        ],
        ["Shapes.Star"] =
        [
            "float Shapes.Star(float2 value, float outerRadius, float innerRadius, int pointCount)",
        ],
        ["Shapes.RegularPolygon"] =
        [
            "float Shapes.RegularPolygon(float2 value, float radius, uint sides)",
        ],
        ["Shapes.Arc"] =
        [
            "float Shapes.Arc(float2 value, float radius, float startAngle, float sweepAngle)",
        ],
        ["Shapes.Sector"] =
        [
            "float Shapes.Sector(float2 value, float radius, float startAngle, float sweepAngle)",
        ],
        ["Shapes.Union"] =
        [
            "float Shapes.Union(float a, float b)",
        ],
        ["Shapes.Intersection"] =
        [
            "float Shapes.Intersection(float a, float b)",
        ],
        ["Shapes.Subtract"] =
        [
            "float Shapes.Subtract(float a, float b)",
        ],
        ["Shapes.SmoothUnion"] =
        [
            "float Shapes.SmoothUnion(float a, float b, float smoothness)",
        ],
        ["Shapes.SmoothIntersection"] =
        [
            "float Shapes.SmoothIntersection(float a, float b, float smoothness)",
        ],
        ["Shapes.SmoothSubtract"] =
        [
            "float Shapes.SmoothSubtract(float a, float b, float smoothness)",
        ],
        ["Shapes.Round"] =
        [
            "float Shapes.Round(float distance, float radius)",
        ],
        ["Shapes.Onion"] =
        [
            "float Shapes.Onion(float distance, float thickness)",
        ],
        ["Raymarch3D.Raymarch3DTraceStatus"] =
        [
            "enum Raymarch3DTraceStatus",
        ],
        ["Raymarch3D.Raymarch3DSettings"] =
        [
            "struct Raymarch3DSettings",
        ],
        ["Raymarch3D.Raymarch3DTraceResult"] =
        [
            "struct Raymarch3DTraceResult",
        ],
        ["Raymarch3D.DefaultSettings"] =
        [
            "Raymarch3DSettings Raymarch3D.DefaultSettings()",
        ],
        ["Raymarch3D.Trace"] =
        [
            "Raymarch3DTraceResult Raymarch3D.Trace(functype(float3) -> float scene, float3 origin, float3 direction)",
            "Raymarch3DTraceResult Raymarch3D.Trace(functype(float3) -> float scene, float3 origin, float3 direction, Raymarch3DSettings settings)",
            "Raymarch3DTraceResult Raymarch3D.Trace(IFunc<float, float3> scene, float3 origin, float3 direction)",
            "Raymarch3DTraceResult Raymarch3D.Trace(IFunc<float, float3> scene, float3 origin, float3 direction, Raymarch3DSettings settings)",
        ],
        ["Raymarch3D.EstimateNormal"] =
        [
            "float3 Raymarch3D.EstimateNormal(functype(float3) -> float scene, float3 position)",
            "float3 Raymarch3D.EstimateNormal(functype(float3) -> float scene, float3 position, float epsilon)",
            "float3 Raymarch3D.EstimateNormal(IFunc<float, float3> scene, float3 position)",
            "float3 Raymarch3D.EstimateNormal(IFunc<float, float3> scene, float3 position, float epsilon)",
        ],
        ["Raymarch3D.SoftShadow"] =
        [
            "float Raymarch3D.SoftShadow(functype(float3) -> float scene, float3 position, float3 normal, float3 lightDirection)",
            "float Raymarch3D.SoftShadow(functype(float3) -> float scene, float3 position, float3 normal, float3 lightDirection, float softness)",
            "float Raymarch3D.SoftShadow(functype(float3) -> float scene, float3 position, float3 normal, float3 lightDirection, float softness, Raymarch3DSettings settings)",
            "float Raymarch3D.SoftShadow(IFunc<float, float3> scene, float3 position, float3 normal, float3 lightDirection)",
            "float Raymarch3D.SoftShadow(IFunc<float, float3> scene, float3 position, float3 normal, float3 lightDirection, float softness)",
            "float Raymarch3D.SoftShadow(IFunc<float, float3> scene, float3 position, float3 normal, float3 lightDirection, float softness, Raymarch3DSettings settings)",
        ],
        ["Raymarch3D.AmbientOcclusion"] =
        [
            "float Raymarch3D.AmbientOcclusion(functype(float3) -> float scene, float3 position, float3 normal)",
            "float Raymarch3D.AmbientOcclusion(functype(float3) -> float scene, float3 position, float3 normal, float radius, int sampleCount)",
            "float Raymarch3D.AmbientOcclusion(IFunc<float, float3> scene, float3 position, float3 normal)",
            "float Raymarch3D.AmbientOcclusion(IFunc<float, float3> scene, float3 position, float3 normal, float radius, int sampleCount)",
        ],
        ["Shapes3D.Sphere"] =
        [
            "float Shapes3D.Sphere(float3 value, float radius)",
        ],
        ["Shapes3D.Box"] =
        [
            "float Shapes3D.Box(float3 value, float3 halfSize)",
        ],
        ["Shapes3D.RoundedBox"] =
        [
            "float Shapes3D.RoundedBox(float3 value, float3 halfSize, float radius)",
        ],
        ["Shapes3D.Ellipsoid"] =
        [
            "float Shapes3D.Ellipsoid(float3 value, float3 radii)",
        ],
        ["Shapes3D.CappedCone"] =
        [
            "float Shapes3D.CappedCone(float3 value, float bottomRadius, float topRadius, float halfHeight)",
        ],
        ["Shapes3D.BoxFrame"] =
        [
            "float Shapes3D.BoxFrame(float3 value, float3 halfSize, float thickness)",
        ],
        ["Shapes3D.HexagonalPrism"] =
        [
            "float Shapes3D.HexagonalPrism(float3 value, float radius, float halfHeight)",
        ],
        ["Shapes3D.TriangularPrism"] =
        [
            "float Shapes3D.TriangularPrism(float3 value, float radius, float halfHeight)",
        ],
        ["Shapes3D.Octahedron"] =
        [
            "float Shapes3D.Octahedron(float3 value, float radius)",
        ],
        ["Shapes3D.Pyramid"] =
        [
            "float Shapes3D.Pyramid(float3 value, float halfBaseSize, float height)",
        ],
        ["Shapes3D.Segment"] =
        [
            "float Shapes3D.Segment(float3 value, float3 segmentStart, float3 segmentEnd)",
        ],
        ["Shapes3D.Capsule"] =
        [
            "float Shapes3D.Capsule(float3 value, float3 segmentStart, float3 segmentEnd, float radius)",
        ],
        ["Shapes3D.Cylinder"] =
        [
            "float Shapes3D.Cylinder(float3 value, float radius, float halfHeight)",
        ],
        ["Shapes3D.Torus"] =
        [
            "float Shapes3D.Torus(float3 value, float majorRadius, float minorRadius)",
        ],
        ["Shapes3D.Plane"] =
        [
            "float Shapes3D.Plane(float3 value, float3 normal, float offset)",
        ],
        ["Shapes3D.Union"] =
        [
            "float Shapes3D.Union(float a, float b)",
        ],
        ["Shapes3D.Intersection"] =
        [
            "float Shapes3D.Intersection(float a, float b)",
        ],
        ["Shapes3D.Subtract"] =
        [
            "float Shapes3D.Subtract(float a, float b)",
        ],
        ["Shapes3D.SmoothUnion"] =
        [
            "float Shapes3D.SmoothUnion(float a, float b, float smoothness)",
        ],
        ["Shapes3D.SmoothIntersection"] =
        [
            "float Shapes3D.SmoothIntersection(float a, float b, float smoothness)",
        ],
        ["Shapes3D.SmoothSubtract"] =
        [
            "float Shapes3D.SmoothSubtract(float a, float b, float smoothness)",
        ],
        ["Shapes3D.Round"] =
        [
            "float Shapes3D.Round(float distance, float radius)",
        ],
        ["Shapes3D.Onion"] =
        [
            "float Shapes3D.Onion(float distance, float thickness)",
        ],
        ["AA.Fill"] =
        [
            "float AA.Fill(float distance)",
            "float AA.Fill(float distance, float softness)",
        ],
        ["AA.Stroke"] =
        [
            "float AA.Stroke(float distance, float width)",
            "float AA.Stroke(float distance, float width, float softness)",
        ],
        ["AA.Outline"] =
        [
            "float AA.Outline(float distance, float width)",
            "float AA.Outline(float distance, float width, float softness)",
        ],
        ["AA.Step"] =
        [
            "float AA.Step(float edge, float value)",
            "float AA.Step(float edge, float value, float softness)",
        ],
        ["AA.InnerOutline"] =
        [
            "float AA.InnerOutline(float distance, float width)",
            "float AA.InnerOutline(float distance, float width, float softness)",
        ],
        ["AA.Softness"] =
        [
            "float AA.Softness(float value)",
        ],
    };

    static readonly string[] RetiredPaths =
    [
        "Math.Clamp01",
        "Math.Remap01",
        "Math.TriangleWave",
        "Math.Oscillate",
        "Math.SafeNormalize2",
        "Math.SafeNormalize3",
        "Math.Rotate2D",
        "Math.RotateAround",
        "UV.PerspectivePlane",
        "UV.PerspectiveFloor",
        "UV.Tunnel",
        "UV.Twirl",
        "UV.LensDistort",
        "UV.Kaleidoscope",
        "UV.Cell",
        "Rand.Pcg2",
        "Rand.Pcg3",
        "Rand.Hash11",
        "Rand.Hash21",
        "Rand.Hash22",
        "Rand.Hash31",
        "Rand.Hash33",
        "Noise.Value21",
        "Noise.Perlin21",
        "Noise.Simplex21",
        "Noise.Simplex31",
        "Noise.DomainWarp21",
        "Noise.Worley21",
        "Composite.Premultiply",
        "Composite.Unpremultiply",
        "Composite.OverPremultiplied",
        "Math3D.RotateAxis",
    ];

    static readonly Regex ForbiddenIdentifier = new(@"\b(point|line|linear)\b", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [Fact]
    public void NamespaceInventory_MatchesPublicLibraries()
    {
        string[] actual = HlsxStandardLibraryRegistry.KnownNamespaces.OrderBy(x => x, StringComparer.Ordinal).ToArray();

        Assert.Equal(ExpectedNamespaces, actual);
    }

    [Fact]
    public void PublicPathAndSignatureInventory_MatchesContracts()
    {
        string[] actualPaths = HlsxStandardLibraryRegistry.All.Select(x => x.Path).ToArray();

        Assert.Equal(ExpectedSignatures.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray(), actualPaths.OrderBy(x => x, StringComparer.Ordinal).ToArray());

        foreach(KeyValuePair<string, string[]> expected in ExpectedSignatures)
        {
            HlsxStandardLibrarySymbol symbol = HlsxStandardLibraryRegistry.ByPath[expected.Key];
            Assert.Equal(expected.Value, symbol.Signatures.ToArray());
        }
    }

    [Fact]
    public void PublicPaths_AreUnique()
    {
        string[] paths = HlsxStandardLibraryRegistry.All.Select(x => x.Path).ToArray();

        Assert.Equal(paths.Length, paths.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(paths.Length, HlsxStandardLibraryRegistry.ByPath.Count);
    }

    [Fact]
    public void RetiredPaths_RemainAbsent()
    {
        for(int i = 0; i < RetiredPaths.Length; i++)
            Assert.False(HlsxStandardLibraryRegistry.ByPath.ContainsKey(RetiredPaths[i]), "Retired standard-library path is registered: " + RetiredPaths[i]);

        Assert.False(HlsxStandardLibraryRegistry.IsKnownNamespace("Composite"));
        Assert.False(HlsxStandardLibraryRegistry.IsKnownNamespace("SDF"));
    }

    [Fact]
    public void OptionalOverloads_PreserveRequiredParameterPrefix()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
        {
            if(symbol.Kind != HlsxStandardLibrarySymbolKind.Function || symbol.Signatures.Count < 2)
                continue;

            ParsedSignature[] signatures = symbol.Signatures.Select(ParseFunctionSignature).ToArray();

            for(int i = 0; i < signatures.Length; i++)
            {
                ParsedSignature longer = signatures[i];
                ParsedSignature[] compatibleShorter = signatures
                    .Where(shorter => shorter.Parameters.Length < longer.Parameters.Length)
                    .Where(shorter => shorter.ReturnType == longer.ReturnType)
                    .Where(shorter => shorter.Parameters.Length > 0 && longer.Parameters.Length > 0)
                    .Where(shorter => shorter.Parameters[0].Type == longer.Parameters[0].Type)
                    .ToArray();

                if(compatibleShorter.Length == 0)
                    continue;

                Assert.True(compatibleShorter.Any(shorter => IsExactParameterPrefix(shorter, longer)), symbol.Path + " inserts or reorders parameters instead of appending optional parameters.");
            }
        }
    }


    [Fact]
    public void EveryApprovedSignature_RewritesToItsCanonicalNativeSymbol()
    {
        foreach(KeyValuePair<string, string[]> expected in ExpectedSignatures)
        {
            HlsxStandardLibrarySymbol symbol = HlsxStandardLibraryRegistry.ByPath[expected.Key];

            for(int i = 0; i < expected.Value.Length; i++)
            {
                string source;

                if(symbol.Kind == HlsxStandardLibrarySymbolKind.Constant)
                {
                    source = "float4 main(float4 value : SV_POSITION) : SV_TARGET { float result = " + symbol.Path + "; return result.xxxx; }";
                }
                else if(symbol.Kind == HlsxStandardLibrarySymbolKind.Type)
                {
                    source = "float4 main(float4 value : SV_POSITION) : SV_TARGET { " + symbol.Name + " result; return float4(0.0, 0.0, 0.0, 1.0); }";
                }
                else
                {
                    ParsedSignature signature = ParseFunctionSignature(expected.Value[i]);
                    string arguments = string.Join(", ", signature.Parameters.Select(parameter => ArgumentForType(parameter.Type)));
                    string declarations = symbol.NamespaceName == "Raymarch3D" ? "float TestDistance(float3 position) { return length(position) - 1.0; } struct TestEvaluator : IFunc<float, float3> { float operator()(float3 position) { return length(position) - 1.0; } }; " : "";
                    string initialization = symbol.NamespaceName == "Raymarch3D" ? "Raymarch3DSettings settings = Raymarch3D.DefaultSettings(); TestEvaluator testScene; " : "";
                    source = declarations + "float4 main(float4 value : SV_POSITION) : SV_TARGET { " + initialization + signature.ReturnType + " result = " + signature.Path + "(" + arguments + "); return float4(0.0, 0.0, 0.0, 1.0); }";
                }

                string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

                Assert.Contains(symbol.Symbol, rewritten, StringComparison.Ordinal);
                Assert.DoesNotContain(symbol.Path, rewritten, StringComparison.Ordinal);
                Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(rewritten), expected.Value[i]);
            }
        }
    }

    [Fact]
    public void PublicSymbols_UseCanonicalNativeNames()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
        {
            Assert.Equal(symbol.Kind == HlsxStandardLibrarySymbolKind.Type ? symbol.Name : "_" + symbol.NamespaceName + "_" + symbol.Name, symbol.Symbol);

            if(symbol.Kind == HlsxStandardLibrarySymbolKind.Type)
            {
                Assert.Contains(symbol.Name, symbol.Hlsl, StringComparison.Ordinal);
                continue;
            }

            if(symbol.Kind == HlsxStandardLibrarySymbolKind.Constant)
            {
                Assert.Contains(symbol.Symbol, symbol.Hlsl, StringComparison.Ordinal);
                continue;
            }

            int matchingDefinitions = CountNativeFunctionDefinitions(symbol.Hlsl, symbol.Symbol);
            Assert.True(symbol.Signatures.Count == matchingDefinitions, $"{symbol.Path} expected {symbol.Signatures.Count} native definitions for {symbol.Symbol}, but found {matchingDefinitions}.");
        }
    }

    [Fact]
    public void Dependencies_ResolveToRegisteredPaths()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
        {
            for(int i = 0; i < symbol.Dependencies.Length; i++)
            {
                string dependency = symbol.Dependencies[i];
                Assert.NotEqual(symbol.Path, dependency);
                Assert.True(HlsxStandardLibraryRegistry.ByPath.ContainsKey(dependency), symbol.Path + " has unknown dependency " + dependency);
                Assert.False(RetiredPaths.Contains(dependency, StringComparer.Ordinal), symbol.Path + " depends on retired path " + dependency);
            }
        }
    }

    [Fact]
    public void Dependencies_AreAcyclic()
    {
        HashSet<string> visited = new(StringComparer.Ordinal);
        HashSet<string> visiting = new(StringComparer.Ordinal);

        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
            Visit(symbol.Path, visited, visiting);
    }

    [Fact]
    public void Documentation_MeetsTheV1MinimumContract()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
        {
            Assert.True(symbol.Documentation.HasSummary, symbol.Path + " has no summary.");

            if(symbol.Kind == HlsxStandardLibrarySymbolKind.Function)
            {
                Assert.True(symbol.Documentation.HasExample, symbol.Path + " has no example.");
                Assert.True(symbol.Documentation.HasFacts, symbol.Path + " has no equivalent or contract facts.");
            }
        }

        Assert.Contains(HlsxStandardLibraryRegistry.ByPath["Math.Rotate"].Documentation.Facts, x => x.Label == "Angle" && x.Value.Contains("Radians", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(HlsxStandardLibraryRegistry.ByPath["Wave.Sine"].Documentation.Facts, x => x.Label == "Phase" && x.Value.Contains("Cycles", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(HlsxStandardLibraryRegistry.ByPath["Blend.Add"].Documentation.Facts, x => x.Label == "Alpha" && x.Value.Contains("Not modified", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(HlsxStandardLibraryRegistry.ByPath["Noise.DomainWarp"].Documentation.Facts, x => x.Label == "Returns" && x.Value.Contains("coordinates", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Constants_ExposeLiteralValueText_AndFunctionsDoNot()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
        {
            if(symbol.Kind == HlsxStandardLibrarySymbolKind.Constant)
                Assert.False(string.IsNullOrWhiteSpace(symbol.ConstantValueText), symbol.Path);
            else
                Assert.Equal("", symbol.ConstantValueText);
        }

        Assert.StartsWith("3.14159265", HlsxStandardLibraryRegistry.ByPath["Math.Pi"].ConstantValueText);
        Assert.StartsWith("6.28318", HlsxStandardLibraryRegistry.ByPath["Math.Tau"].ConstantValueText);
    }

    [Fact]
    public void SignaturesAndEmittedHlsl_AvoidForbiddenIdentifiers()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
        {
            for(int i = 0; i < symbol.Signatures.Count; i++)
                Assert.False(ForbiddenIdentifier.IsMatch(symbol.Signatures[i]), "Forbidden HLSL identifier in signature: " + symbol.Signatures[i]);

            Assert.False(ForbiddenIdentifier.IsMatch(symbol.Hlsl), "Forbidden HLSL identifier in emitted source for " + symbol.Path);
        }
    }

    [Fact]
    public void StandardLibraryPaths_DoNotCollideWithEngineValuePaths()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
            Assert.False(HlsxEngineValuePaths.IsEngineValuePath(symbol.Path), symbol.Path);
    }


    static int CountNativeFunctionDefinitions(string hlsl, string symbol)
    {
        string pattern = @"(?ms)^\s*(?:static\s+)?[A-Za-z_][A-Za-z0-9_]*\s+" + Regex.Escape(symbol) + @"\s*\([^;{}]*\)\s*\{";
        return Regex.Matches(hlsl, pattern, RegexOptions.CultureInvariant).Count;
    }

    static void Visit(string path, HashSet<string> visited, HashSet<string> visiting)
    {
        if(visited.Contains(path))
            return;

        Assert.True(visiting.Add(path), "Circular standard-library dependency detected at " + path);

        HlsxStandardLibrarySymbol symbol = HlsxStandardLibraryRegistry.ByPath[path];

        for(int i = 0; i < symbol.Dependencies.Length; i++)
            Visit(symbol.Dependencies[i], visited, visiting);

        _ = visiting.Remove(path);
        _ = visited.Add(path);
    }

    static bool IsExactParameterPrefix(ParsedSignature shorter, ParsedSignature longer)
    {
        if(shorter.Parameters.Length >= longer.Parameters.Length)
            return false;

        for(int i = 0; i < shorter.Parameters.Length; i++)
            if(shorter.Parameters[i] != longer.Parameters[i])
                return false;

        return true;
    }


    static string ArgumentForType(string type)
    {
        return type switch
        {
            "float" => "0.5",
            "float2" => "float2(0.25, 0.75)",
            "float3" => "float3(0.25, 0.5, 0.75)",
            "float4" => "float4(0.25, 0.5, 0.75, 1.0)",
            "int" => "4",
            "uint" => "1u",
            "uint2" => "uint2(1u, 2u)",
            "int3" => "int3(2, 3, 4)",
            "uint3" => "uint3(1u, 2u, 3u)",
            "bool" => "true",
            "functype(float3) -> float" => "TestDistance",
            "IFunc<float, float3>" => "testScene",
            "Raymarch3DSettings" => "settings",
            _ => throw new InvalidOperationException("No standard-library test argument for type " + type)
        };
    }

    static ParsedSignature ParseFunctionSignature(string signature)
    {
        int returnSeparator = signature.IndexOf(' ');
        int open = signature.IndexOf('(', returnSeparator + 1);
        int close = signature.LastIndexOf(')');

        Assert.True(returnSeparator > 0 && open > returnSeparator && close > open, "Invalid function signature: " + signature);

        string returnType = signature[..returnSeparator];
        string path = signature[(returnSeparator + 1)..open];
        string parameterText = signature[(open + 1)..close];

        if(parameterText.Length == 0)
            return new ParsedSignature(returnType, path, []);

        string[] pieces = SplitSignatureParameters(parameterText);
        SignatureParameter[] parameters = new SignatureParameter[pieces.Length];

        for(int i = 0; i < pieces.Length; i++)
        {
            int separator = pieces[i].LastIndexOf(' ');
            Assert.True(separator > 0 && separator < pieces[i].Length - 1, "Invalid parameter in signature: " + signature);
            parameters[i] = new SignatureParameter(pieces[i][..separator], pieces[i][(separator + 1)..]);
        }

        return new ParsedSignature(returnType, path, parameters);
    }

    static string[] SplitSignatureParameters(string parameterText)
    {
        List<string> parts = [];
        int start = 0;
        int parens = 0;
        int angles = 0;
        for(int i = 0; i < parameterText.Length; i++)
        {
            char token = parameterText[i];
            if(token == '(') parens++;
            else if(token == ')') parens--;
            else if(token == '<') angles++;
            else if(token == '>') angles = System.Math.Max(0, angles - 1);
            else if(token == ',' && parens == 0 && angles == 0)
            {
                parts.Add(parameterText[start..i].Trim());
                start = i + 1;
            }
        }
        parts.Add(parameterText[start..].Trim());
        return parts.ToArray();
    }

    readonly record struct ParsedSignature(string ReturnType, string Path, SignatureParameter[] Parameters);
    readonly record struct SignatureParameter(string Type, string Name);
}