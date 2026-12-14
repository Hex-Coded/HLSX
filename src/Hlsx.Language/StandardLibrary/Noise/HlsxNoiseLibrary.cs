using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.Noise;
public static class HlsxNoiseLibrary
{
    const string Namespace = "Noise";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Value", ["float Noise.Value(float2 value)"], Docs.Function("Returns smooth 2D value noise from hashed lattice values.", range: "0 to 1", equivalent: "Four Rand.Hash lattice samples with cubic interpolation.", warning: "Value noise is inexpensive but can reveal its square lattice at high contrast.", example: "float clouds = Noise.Value(uv * 6.0);"), """
float _Noise_Value(float2 value)
{
    float2 cell = floor(value);
    float2 local = frac(value);
    float2 blend = local * local * (3.0 - 2.0 * local);
    float cornerA = _Rand_Hash(cell);
    float cornerB = _Rand_Hash(cell + float2(1.0, 0.0));
    float cornerC = _Rand_Hash(cell + float2(0.0, 1.0));
    float cornerD = _Rand_Hash(cell + float2(1.0, 1.0));
    return lerp(lerp(cornerA, cornerB, blend.x), lerp(cornerC, cornerD, blend.x), blend.y);
}
""", "Rand.Hash"),
        F("Perlin", ["float Noise.Perlin(float2 value)"], Docs.Function("Returns classic 2D gradient noise with quintic interpolation.", range: "Approximately -1 to 1", equivalent: "Dot products against four hashed unit gradients.", warning: "Like all lattice gradient noise, strong axis-aligned scaling can expose directional structure.", example: "float terrain = Noise.Perlin(uv * 8.0);"), """
float2 _Noise_PerlinGradient2(float2 cell)
{
    float angle = _Rand_Hash(cell) * _Math_Tau;
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return float2(cosineValue, sineValue);
}
float _Noise_Perlin(float2 value)
{
    float2 cell = floor(value);
    float2 local = frac(value);
    float2 blend = local * local * local * (local * (local * 6.0 - 15.0) + 10.0);
    float cornerA = dot(_Noise_PerlinGradient2(cell), local);
    float cornerB = dot(_Noise_PerlinGradient2(cell + float2(1.0, 0.0)), local - float2(1.0, 0.0));
    float cornerC = dot(_Noise_PerlinGradient2(cell + float2(0.0, 1.0)), local - float2(0.0, 1.0));
    float cornerD = dot(_Noise_PerlinGradient2(cell + float2(1.0, 1.0)), local - float2(1.0, 1.0));
    return lerp(lerp(cornerA, cornerB, blend.x), lerp(cornerC, cornerD, blend.x), blend.y) * 1.41421356237;
}
""", "Rand.Hash", "Math.Tau"),
        F("Simplex",
            [
                "float Noise.Simplex(float2 value)",
                "float Noise.Simplex(float3 value)"
            ],
            Docs.Function(
                "Returns signed simplex gradient noise in 2D or 3D.",
                range: "Approximately -1 to 1",
                equivalent: "Skewed-lattice gradient contributions.",
                warning: "The output is signed; use value * 0.5 + 0.5 when a normalized mask is required. The float3 overload costs more but produces true temporal or volumetric evolution.",
                example: "float evolving = Noise.Simplex(float3(uv * 5.0, Time * 0.25));",
                facts: [Docs.Info("Overloads", "float2 · float3")]),
            """
float2 _Noise_SimplexGradient2(float2 cell)
{
    float angle = _Rand_Hash(cell) * _Math_Tau;
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return float2(cosineValue, sineValue);
}
float3 _Noise_SimplexGradient3(float3 cell)
{
    float2 hashValue = _Rand_Hash3(cell).xy;
    float z = 1.0 - 2.0 * hashValue.x;
    float radial = sqrt(max(1.0 - z * z, 0.0));
    float angle = hashValue.y * _Math_Tau;
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return float3(radial * cosineValue, radial * sineValue, z);
}
float _Noise_Simplex(float2 value)
{
    const float skew = 0.3660254037844386;
    const float unskew = 0.2113248654051871;
    float2 cell = floor(value + (value.x + value.y) * skew);
    float2 corner0 = value - cell + (cell.x + cell.y) * unskew;
    float chooseX = 1.0 - step(corner0.x, corner0.y);
    float2 offset1 = float2(chooseX, 1.0 - chooseX);
    float2 corner1 = corner0 - offset1 + unskew;
    float2 corner2 = corner0 - 1.0 + 2.0 * unskew;
    float3 attenuation = max(0.5 - float3(dot(corner0, corner0), dot(corner1, corner1), dot(corner2, corner2)), 0.0);
    attenuation *= attenuation;
    attenuation *= attenuation;
    float3 contribution = attenuation * float3(dot(_Noise_SimplexGradient2(cell), corner0), dot(_Noise_SimplexGradient2(cell + offset1), corner1), dot(_Noise_SimplexGradient2(cell + 1.0), corner2));
    return dot(contribution, 70.0.xxx);
}
float _Noise_Simplex(float3 value)
{
    const float skew = 0.3333333333333333;
    const float unskew = 0.1666666666666667;
    float3 cell = floor(value + (value.x + value.y + value.z) * skew);
    float3 corner0 = value - cell + (cell.x + cell.y + cell.z) * unskew;
    float3 rank;
    rank.x = step(corner0.y, corner0.x) + step(corner0.z, corner0.x);
    rank.y = step(corner0.x, corner0.y) + step(corner0.z, corner0.y);
    rank.z = step(corner0.x, corner0.z) + step(corner0.y, corner0.z);
    float3 offset1 = step(1.5, rank);
    float3 offset2 = step(0.5, rank);
    float3 corner1 = corner0 - offset1 + unskew;
    float3 corner2 = corner0 - offset2 + 2.0 * unskew;
    float3 corner3 = corner0 - 1.0 + 3.0 * unskew;
    float4 attenuation = max(0.6 - float4(dot(corner0, corner0), dot(corner1, corner1), dot(corner2, corner2), dot(corner3, corner3)), 0.0);
    attenuation *= attenuation;
    attenuation *= attenuation;
    float4 contribution = attenuation * float4(dot(_Noise_SimplexGradient3(cell), corner0), dot(_Noise_SimplexGradient3(cell + offset1), corner1), dot(_Noise_SimplexGradient3(cell + offset2), corner2), dot(_Noise_SimplexGradient3(cell + 1.0), corner3));
    return dot(contribution, 32.0.xxxx);
}
""",
            "Rand.Hash",
            "Rand.Hash3",
            "Math.Tau"),
        F("Fbm",
            [
                "float Noise.Fbm(float2 value)",
                "float Noise.Fbm(float3 value)",
                "float Noise.Fbm(float2 value, int octaves, float lacunarity, float gain)",
                "float Noise.Fbm(float3 value, int octaves, float lacunarity, float gain)"
            ],
            Docs.Function("Accumulates rotated simplex octaves into fractal Brownian motion.", range: "Approximately -1 to 1", equivalent: "Sum of noise(value * frequency) * amplitude.", warning: "Each octave adds another noise evaluation; high gain or excessive frequency can alias at pixel scale.", example: "float terrain = Noise.Fbm(uv * 4.0);", facts: [Docs.Positive("Default", "5 octaves · lacunarity 2 · gain 0.5"), Docs.Info("Advanced", "Configurable overloads are capped at 8 octaves")]),
            """
float2 _Noise_FbmAdvance2(float2 value, float lacunarity)
{
    float2 rotated = float2(value.x * 0.8 - value.y * 0.6, value.x * 0.6 + value.y * 0.8);
    return rotated * lacunarity + float2(17.13, 9.71);
}
float3 _Noise_FbmAdvance3(float3 value, float lacunarity)
{
    float2 xy = float2(value.x * 0.8 - value.y * 0.6, value.x * 0.6 + value.y * 0.8);
    value.xy = xy;
    float2 yz = float2(value.y * 0.6 - value.z * 0.8, value.y * 0.8 + value.z * 0.6);
    value.yz = yz;
    return value * lacunarity + float3(13.17, 7.31, 19.43);
}
float _Noise_Fbm(float2 value)
{
    float amplitude = 0.5;
    float total = 0.0;
    [ForceUnroll]
    for(int octave = 0; octave < 5; octave++)
    {
        total += _Noise_Simplex(value) * amplitude;
        value = _Noise_FbmAdvance2(value, 2.0);
        amplitude *= 0.5;
    }
    return total * 1.032258064516129;
}
float _Noise_Fbm(float3 value)
{
    float amplitude = 0.5;
    float total = 0.0;
    [ForceUnroll]
    for(int octave = 0; octave < 5; octave++)
    {
        total += _Noise_Simplex(value) * amplitude;
        value = _Noise_FbmAdvance3(value, 2.0);
        amplitude *= 0.5;
    }
    return total * 1.032258064516129;
}
float _Noise_Fbm(float2 value, int octaves, float lacunarity, float gain)
{
    float safeLacunarity = max(abs(lacunarity), 0.0001);
    float safeGain = abs(gain);
    float amplitude = 0.5;
    float total = 0.0;
    float normalization = 0.0;
    int count = clamp(octaves, 1, 8);
    [loop]
    for(int octave = 0; octave < count; octave++)
    {
        total += _Noise_Simplex(value) * amplitude;
        normalization += amplitude;
        value = _Noise_FbmAdvance2(value, safeLacunarity);
        amplitude *= safeGain;
    }
    return total * rcp(max(normalization, 0.000001));
}
float _Noise_Fbm(float3 value, int octaves, float lacunarity, float gain)
{
    float safeLacunarity = max(abs(lacunarity), 0.0001);
    float safeGain = abs(gain);
    float amplitude = 0.5;
    float total = 0.0;
    float normalization = 0.0;
    int count = clamp(octaves, 1, 8);
    [loop]
    for(int octave = 0; octave < count; octave++)
    {
        total += _Noise_Simplex(value) * amplitude;
        normalization += amplitude;
        value = _Noise_FbmAdvance3(value, safeLacunarity);
        amplitude *= safeGain;
    }
    return total * rcp(max(normalization, 0.000001));
}
""", "Noise.Simplex"),
        F("Turbulence",
            [
                "float Noise.Turbulence(float2 value)",
                "float Noise.Turbulence(float3 value)",
                "float Noise.Turbulence(float2 value, int octaves, float lacunarity, float gain)",
                "float Noise.Turbulence(float3 value, int octaves, float lacunarity, float gain)"
            ],
            Docs.Function("Accumulates the absolute value of simplex octaves for billowing detail.", range: "0 to 1", equivalent: "FBM using abs(noise) at each octave.", warning: "The folded zero crossings create sharp creases and can alias when heavily scaled.", example: "float smoke = Noise.Turbulence(float3(uv * 5.0, Time * 0.2));", facts: [Docs.Positive("Useful for", "Smoke · fire · marble · turbulent flow")]),
            """
float2 _Noise_TurbulenceAdvance2(float2 value, float lacunarity)
{
    float2 rotated = float2(value.x * 0.8 - value.y * 0.6, value.x * 0.6 + value.y * 0.8);
    return rotated * lacunarity + float2(11.47, 23.19);
}
float3 _Noise_TurbulenceAdvance3(float3 value, float lacunarity)
{
    float2 xy = float2(value.x * 0.8 - value.y * 0.6, value.x * 0.6 + value.y * 0.8);
    value.xy = xy;
    float2 yz = float2(value.y * 0.6 - value.z * 0.8, value.y * 0.8 + value.z * 0.6);
    value.yz = yz;
    return value * lacunarity + float3(5.83, 29.11, 17.67);
}
float _Noise_Turbulence(float2 value)
{
    float amplitude = 0.5;
    float total = 0.0;
    [ForceUnroll]
    for(int octave = 0; octave < 5; octave++)
    {
        total += abs(_Noise_Simplex(value)) * amplitude;
        value = _Noise_TurbulenceAdvance2(value, 2.0);
        amplitude *= 0.5;
    }
    return saturate(total * 1.032258064516129);
}
float _Noise_Turbulence(float3 value)
{
    float amplitude = 0.5;
    float total = 0.0;
    [ForceUnroll]
    for(int octave = 0; octave < 5; octave++)
    {
        total += abs(_Noise_Simplex(value)) * amplitude;
        value = _Noise_TurbulenceAdvance3(value, 2.0);
        amplitude *= 0.5;
    }
    return saturate(total * 1.032258064516129);
}
float _Noise_Turbulence(float2 value, int octaves, float lacunarity, float gain)
{
    float safeLacunarity = max(abs(lacunarity), 0.0001);
    float safeGain = abs(gain);
    float amplitude = 0.5;
    float total = 0.0;
    float normalization = 0.0;
    int count = clamp(octaves, 1, 8);
    [loop]
    for(int octave = 0; octave < count; octave++)
    {
        total += abs(_Noise_Simplex(value)) * amplitude;
        normalization += amplitude;
        value = _Noise_TurbulenceAdvance2(value, safeLacunarity);
        amplitude *= safeGain;
    }
    return saturate(total * rcp(max(normalization, 0.000001)));
}
float _Noise_Turbulence(float3 value, int octaves, float lacunarity, float gain)
{
    float safeLacunarity = max(abs(lacunarity), 0.0001);
    float safeGain = abs(gain);
    float amplitude = 0.5;
    float total = 0.0;
    float normalization = 0.0;
    int count = clamp(octaves, 1, 8);
    [loop]
    for(int octave = 0; octave < count; octave++)
    {
        total += abs(_Noise_Simplex(value)) * amplitude;
        normalization += amplitude;
        value = _Noise_TurbulenceAdvance3(value, safeLacunarity);
        amplitude *= safeGain;
    }
    return saturate(total * rcp(max(normalization, 0.000001)));
}
""", "Noise.Simplex"),
        F("Ridged",
            [
                "float Noise.Ridged(float2 value)",
                "float Noise.Ridged(float3 value)",
                "float Noise.Ridged(float2 value, int octaves, float lacunarity, float gain)",
                "float Noise.Ridged(float3 value, int octaves, float lacunarity, float gain)"
            ],
            Docs.Function("Accumulates inverted, squared simplex ridges.", range: "0 to 1", equivalent: "FBM using pow(1 - abs(noise), 2) per octave.", warning: "Sharp ridges emphasize high frequencies; reduce scale or octave count when shimmering appears.", example: "float mountains = Noise.Ridged(uv * 4.0);", facts: [Docs.Positive("Useful for", "Ridges · veins · cracks · folded terrain")]),
            """
float2 _Noise_RidgedAdvance2(float2 value, float lacunarity)
{
    float2 rotated = float2(value.x * 0.8 - value.y * 0.6, value.x * 0.6 + value.y * 0.8);
    return rotated * lacunarity + float2(31.07, 13.79);
}
float3 _Noise_RidgedAdvance3(float3 value, float lacunarity)
{
    float2 xy = float2(value.x * 0.8 - value.y * 0.6, value.x * 0.6 + value.y * 0.8);
    value.xy = xy;
    float2 yz = float2(value.y * 0.6 - value.z * 0.8, value.y * 0.8 + value.z * 0.6);
    value.yz = yz;
    return value * lacunarity + float3(37.13, 3.91, 23.53);
}
float _Noise_RidgedSample2(float2 value)
{
    float ridge = 1.0 - saturate(abs(_Noise_Simplex(value)));
    return ridge * ridge;
}
float _Noise_RidgedSample3(float3 value)
{
    float ridge = 1.0 - saturate(abs(_Noise_Simplex(value)));
    return ridge * ridge;
}
float _Noise_Ridged(float2 value)
{
    float amplitude = 0.5;
    float total = 0.0;
    [ForceUnroll]
    for(int octave = 0; octave < 5; octave++)
    {
        total += _Noise_RidgedSample2(value) * amplitude;
        value = _Noise_RidgedAdvance2(value, 2.0);
        amplitude *= 0.5;
    }
    return saturate(total * 1.032258064516129);
}
float _Noise_Ridged(float3 value)
{
    float amplitude = 0.5;
    float total = 0.0;
    [ForceUnroll]
    for(int octave = 0; octave < 5; octave++)
    {
        total += _Noise_RidgedSample3(value) * amplitude;
        value = _Noise_RidgedAdvance3(value, 2.0);
        amplitude *= 0.5;
    }
    return saturate(total * 1.032258064516129);
}
float _Noise_Ridged(float2 value, int octaves, float lacunarity, float gain)
{
    float safeLacunarity = max(abs(lacunarity), 0.0001);
    float safeGain = abs(gain);
    float amplitude = 0.5;
    float total = 0.0;
    float normalization = 0.0;
    int count = clamp(octaves, 1, 8);
    [loop]
    for(int octave = 0; octave < count; octave++)
    {
        total += _Noise_RidgedSample2(value) * amplitude;
        normalization += amplitude;
        value = _Noise_RidgedAdvance2(value, safeLacunarity);
        amplitude *= safeGain;
    }
    return saturate(total * rcp(max(normalization, 0.000001)));
}
float _Noise_Ridged(float3 value, int octaves, float lacunarity, float gain)
{
    float safeLacunarity = max(abs(lacunarity), 0.0001);
    float safeGain = abs(gain);
    float amplitude = 0.5;
    float total = 0.0;
    float normalization = 0.0;
    int count = clamp(octaves, 1, 8);
    [loop]
    for(int octave = 0; octave < count; octave++)
    {
        total += _Noise_RidgedSample3(value) * amplitude;
        normalization += amplitude;
        value = _Noise_RidgedAdvance3(value, safeLacunarity);
        amplitude *= safeGain;
    }
    return saturate(total * rcp(max(normalization, 0.000001)));
}
""", "Noise.Simplex"),
        F("DomainWarp",
            [
                "float2 Noise.DomainWarp(float2 value, float strength)",
                "float2 Noise.DomainWarp(float2 value, float strength, int octaves)"
            ],
            Docs.Function("Offsets 2D coordinates with two decorrelated FBM fields.", equivalent: "value + float2(Fbm(value + offsetA), Fbm(value + offsetB)) * strength", warning: "Large strength values can fold the coordinate field, and each call evaluates two FBM stacks.", example: "float2 warped = Noise.DomainWarp(uv * 4.0, 0.7);", facts: [Docs.Positive("Returns", "Warped coordinates, not a final noise value"), Docs.Info("Composition", "Feed the result into Noise, SDF, or texture sampling")]),
            """
float2 _Noise_DomainWarp(float2 value, float strength)
{
    float2 offset = float2(_Noise_Fbm(value + float2(19.17, 3.11)), _Noise_Fbm(value + float2(-7.43, 27.29)));
    return value + offset * strength;
}
float2 _Noise_DomainWarp(float2 value, float strength, int octaves)
{
    float2 offset = float2(_Noise_Fbm(value + float2(19.17, 3.11), octaves, 2.0, 0.5), _Noise_Fbm(value + float2(-7.43, 27.29), octaves, 2.0, 0.5));
    return value + offset * strength;
}
""", "Noise.Fbm"),
        F("Worley", ["float Noise.Worley(float2 value)"], Docs.Function("Returns distance to the nearest jittered cellular feature.", range: "0 to 1", equivalent: "Nearest feature distance across a 3 by 3 cell neighborhood.", warning: "This returns only the nearest-distance field; use Noise.WorleyInfo when cell identity, edge distance, or second-nearest distance is required.", example: "float cells = Noise.Worley(uv * 12.0);"), """
float _Noise_Worley(float2 value)
{
    float2 cell = floor(value);
    float2 local = frac(value);
    float bestSquared = 8.0;
    [ForceUnroll]
    for(int y = -1; y <= 1; y++)
    {
        [ForceUnroll]
        for(int x = -1; x <= 1; x++)
        {
            float2 cellOffset = float2(x, y);
            float2 feature = _Rand_Hash2(cell + cellOffset);
            float2 delta = cellOffset + feature - local;
            bestSquared = min(bestSquared, dot(delta, delta));
        }
    }
    return saturate(sqrt(bestSquared) * 0.7071067811865475);
}
""", "Rand.Hash2"),
        F("WorleyInfo",
            ["WorleyResult Noise.WorleyInfo(float2 value)"],
            Docs.Function(
                "Returns detailed cellular-noise information for the nearest feature and cell boundary.",
                range: "Nearest, SecondNearest, and Edge are normalized cell-space distances",
                equivalent: "Nearest and second-nearest feature search followed by a Voronoi boundary pass.",
                warning: "This costs substantially more than Noise.Worley because it tracks two features and performs a second neighborhood scan.",
                example: "WorleyResult cells = Noise.WorleyInfo(uv * 12.0);",
                facts:
                [
                    Docs.Info("Nearest", "Distance to the nearest feature"),
                    Docs.Info("SecondNearest", "Distance to the second-nearest feature"),
                    Docs.Info("Edge", "Distance to the nearest Voronoi boundary"),
                    Docs.Info("Cell", "Integer coordinate of the nearest feature cell"),
                    Docs.Info("CellId", "Stable hash of Cell")
                ]),
            """
struct WorleyResult
{
    float Nearest;
    float SecondNearest;
    float Edge;
    float2 Cell;
    uint CellId;
};
WorleyResult _Noise_WorleyInfo(float2 value)
{
    float2 baseCell = floor(value);
    float2 local = frac(value);
    float nearestSquared = 8.0;
    float secondNearestSquared = 8.0;
    float2 nearestDelta = 0.0;
    float2 nearestCell = baseCell;
    [ForceUnroll]
    for(int y = -1; y <= 1; y++)
    {
        [ForceUnroll]
        for(int x = -1; x <= 1; x++)
        {
            float2 cellOffset = float2(x, y);
            float2 candidateCell = baseCell + cellOffset;
            float2 feature = _Rand_Hash2(candidateCell);
            float2 delta = cellOffset + feature - local;
            float distanceSquared = dot(delta, delta);
            float previousNearestSquared = nearestSquared;
            float replacesNearest = 1.0 - step(previousNearestSquared, distanceSquared);
            secondNearestSquared = lerp(min(secondNearestSquared, distanceSquared), previousNearestSquared, replacesNearest);
            nearestSquared = min(previousNearestSquared, distanceSquared);
            nearestDelta = lerp(nearestDelta, delta, replacesNearest);
            nearestCell = lerp(nearestCell, candidateCell, replacesNearest);
        }
    }
    float edgeDistance = 8.0;
    float minimumSeparationSquared = _Math_Epsilon * _Math_Epsilon;
    [ForceUnroll]
    for(int y = -2; y <= 2; y++)
    {
        [ForceUnroll]
        for(int x = -2; x <= 2; x++)
        {
            float2 candidateCell = nearestCell + float2(x, y);
            float2 feature = _Rand_Hash2(candidateCell);
            float2 delta = candidateCell - baseCell + feature - local;
            float2 separation = delta - nearestDelta;
            float separationLengthSquared = dot(separation, separation);
            float validSeparation = step(minimumSeparationSquared, separationLengthSquared);
            float2 normal = separation * rsqrt(max(separationLengthSquared, minimumSeparationSquared));
            float candidateEdgeDistance = dot(0.5 * (nearestDelta + delta), normal);
            edgeDistance = min(edgeDistance, lerp(edgeDistance, candidateEdgeDistance, validSeparation));
        }
    }
    uint2 cellHash = _Rand_Pcg(asuint(nearestCell));
    WorleyResult result;
    result.Nearest = saturate(sqrt(nearestSquared) * 0.7071067811865475);
    result.SecondNearest = saturate(sqrt(secondNearestSquared) * 0.7071067811865475);
    result.Edge = saturate(max(edgeDistance, 0.0) * 0.7071067811865475);
    result.Cell = nearestCell;
    result.CellId = cellHash.x ^ (cellHash.y * 2654435761u);
    return result;
}
""",
            "Math.Epsilon",
            "Rand.Hash2",
            "Rand.Pcg"),
        F("Curl",
            [
                "float2 Noise.Curl(float2 value)",
                "float3 Noise.Curl(float3 value)"
            ],
            Docs.Function(
                "Returns a divergence-free curl field derived from simplex noise.",
                equivalent: "Central finite differences of scalar noise in 2D and a decorrelated vector potential in 3D.",
                warning: "The float3 overload is expensive because it evaluates multiple 3D simplex fields.",
                example: "float2 flow = Noise.Curl(uv * 3.0 + Time * 0.1);",
                facts:
                [
                    Docs.Info("2D", "Perpendicular gradient from 4 simplex samples"),
                    Docs.Info("3D", "Curl of a three-channel vector potential from 12 simplex samples")
                ]),
            """
float2 _Noise_Curl(float2 value)
{
    const float epsilon = 0.01;
    float dx = _Noise_Simplex(value + float2(epsilon, 0.0)) - _Noise_Simplex(value - float2(epsilon, 0.0));
    float dy = _Noise_Simplex(value + float2(0.0, epsilon)) - _Noise_Simplex(value - float2(0.0, epsilon));
    return float2(dy, -dx) * (0.5 / epsilon);
}
float3 _Noise_Curl(float3 value)
{
    const float epsilon = 0.01;
    const float3 potentialYSeed = float3(19.1, 33.4, 47.2);
    const float3 potentialZSeed = float3(74.2, 12.8, 58.3);
    float3 offsetX = float3(epsilon, 0.0, 0.0);
    float3 offsetY = float3(0.0, epsilon, 0.0);
    float3 offsetZ = float3(0.0, 0.0, epsilon);
    float inverseSpan = 0.5 / epsilon;
    float dFzDy = (_Noise_Simplex(value + potentialZSeed + offsetY) - _Noise_Simplex(value + potentialZSeed - offsetY)) * inverseSpan;
    float dFyDz = (_Noise_Simplex(value + potentialYSeed + offsetZ) - _Noise_Simplex(value + potentialYSeed - offsetZ)) * inverseSpan;
    float dFxDz = (_Noise_Simplex(value + offsetZ) - _Noise_Simplex(value - offsetZ)) * inverseSpan;
    float dFzDx = (_Noise_Simplex(value + potentialZSeed + offsetX) - _Noise_Simplex(value + potentialZSeed - offsetX)) * inverseSpan;
    float dFyDx = (_Noise_Simplex(value + potentialYSeed + offsetX) - _Noise_Simplex(value + potentialYSeed - offsetX)) * inverseSpan;
    float dFxDy = (_Noise_Simplex(value + offsetY) - _Noise_Simplex(value - offsetY)) * inverseSpan;
    return float3(dFzDy - dFyDz, dFxDz - dFzDx, dFyDx - dFxDy);
}
""",
            "Noise.Simplex")

    });
    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
