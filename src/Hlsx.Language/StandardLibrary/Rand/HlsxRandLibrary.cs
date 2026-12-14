using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;

namespace Hlsx.Language.StandardLibrary.Rand;

public static class HlsxRandLibrary
{
    const string Namespace = "Rand";

    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        F("Pcg",
            [
                "uint Rand.Pcg(uint value)",
                "uint2 Rand.Pcg(uint2 value)",
                "uint3 Rand.Pcg(uint3 value)"
            ],
            Docs.Function(
                "Returns a deterministic PCG-style integer hash.",
                equivalent: "PCG permutation specialized for the input dimension.",
                warning: "This is a deterministic hash, not mutable random state.",
                example: "uint3 hashed = Rand.Pcg(cellId);",
                facts:
                [
                    Docs.Info("Overloads", "uint · uint2 · uint3"),
                    Docs.Positive("Use", "Stable integer seed scrambling")
                ]),
            """
uint _Rand_Pcg(uint value)
{
    uint state = value * 747796405u + 2891336453u;
    uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
    return (word >> 22u) ^ word;
}
uint2 _Rand_Pcg(uint2 value)
{
    value = value * 1664525u + 1013904223u;
    value.x += value.y * 1664525u;
    value.y += value.x * 1664525u;
    value ^= value >> 16u;
    value.x += value.y * 1664525u;
    value.y += value.x * 1664525u;
    value ^= value >> 16u;
    return value;
}
uint3 _Rand_Pcg(uint3 value)
{
    value = value * 1664525u + 1013904223u;
    value.x += value.y * value.z;
    value.y += value.z * value.x;
    value.z += value.x * value.y;
    value ^= value >> 16u;
    value.x += value.y * value.z;
    value.y += value.z * value.x;
    value.z += value.x * value.y;
    return value;
}
"""),

        F("Hash",
            [
                "float Rand.Hash(float seed)",
                "float Rand.Hash(float2 seed)",
                "float Rand.Hash(float3 seed)"
            ],
            Docs.Function(
                "Hashes a scalar or vector seed into one normalized float.",
                range: "0 to below 1",
                equivalent: "Bit-cast seed → Rand.Pcg → normalize uint",
                warning: "Hashes are discontinuous. Use Noise functions when spatial continuity is required.",
                example: "float random = Rand.Hash(cellId);",
                facts: [Docs.Info("Overloads", "float · float2 · float3")]),
            """
float _Rand_Hash(float seed)
{
    return _Rand_Pcg(asuint(seed)) * (1.0 / 4294967296.0);
}
float _Rand_Hash(float2 seed)
{
    return _Rand_Pcg(asuint(seed)).x * (1.0 / 4294967296.0);
}
float _Rand_Hash(float3 seed)
{
    return _Rand_Pcg(asuint(seed)).x * (1.0 / 4294967296.0);
}
""",
            "Rand.Pcg"),

        F("Hash2",
            ["float2 Rand.Hash2(float2 seed)"],
            Docs.Function("Hashes a float2 seed into two normalized floats.", range: "0 to below 1 per component", equivalent: "Bit-cast seed → Rand.Pcg → normalize uint2", warning: "Hashes are discontinuous. Use Noise functions when spatial continuity is required.", example: "float2 random = Rand.Hash2(cellId);"),
            """
float2 _Rand_Hash2(float2 seed)
{
    return _Rand_Pcg(asuint(seed)) * (1.0 / 4294967296.0);
}
""",
            "Rand.Pcg"),

        F("Hash3",
            ["float3 Rand.Hash3(float3 seed)"],
            Docs.Function("Hashes a float3 seed into three normalized floats.", range: "0 to below 1 per component", equivalent: "Bit-cast seed → Rand.Pcg → normalize uint3", warning: "Hashes are discontinuous. Use Noise functions when spatial continuity is required.", example: "float3 random = Rand.Hash3(cellId);"),
            """
float3 _Rand_Hash3(float3 seed)
{
    return _Rand_Pcg(asuint(seed)) * (1.0 / 4294967296.0);
}
""",
            "Rand.Pcg"),

        F("Range",
            ["float Rand.Range(float seed, float minValue, float maxValue)"],
            Docs.Function("Maps a deterministic hash into a scalar range.", range: "minValue inclusive, maxValue exclusive", equivalent: "lerp(minValue, maxValue, Rand.Hash(seed))", warning: "Changing the seed by tiny floating-point amounts changes its bit pattern rather than producing smooth noise.", example: "float size = Rand.Range(cellId.x, 0.2, 0.8);"),
            """
float _Rand_Range(float seed, float minValue, float maxValue)
{
    return lerp(minValue, maxValue, _Rand_Hash(seed));
}
""",
            "Rand.Hash"),

        F("Direction2",
            ["float2 Rand.Direction2(float seed)"],
            Docs.Function("Returns a uniformly distributed unit direction in 2D.", range: "Length 1", equivalent: "float2(cos(randomAngle), sin(randomAngle))", example: "float2 direction = Rand.Direction2(seed);"),
            """
float2 _Rand_Direction2(float seed)
{
    float angle = _Rand_Hash(seed) * _Math_Tau;
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return float2(cosineValue, sineValue);
}
""",
            "Rand.Hash",
            "Math.Tau"),

        F("Direction3",
            ["float3 Rand.Direction3(float2 seed)"],
            Docs.Function("Returns a uniformly distributed unit direction in 3D.", range: "Length 1", equivalent: "Uniform position on a unit sphere surface.", warning: "Normalizing a random cube position is not uniform; this uses uniform z and azimuth instead.", example: "float3 direction = Rand.Direction3(seed);"),
            """
float3 _Rand_Direction3(float2 seed)
{
    float2 randomValue = _Rand_Hash2(seed);
    float z = 1.0 - 2.0 * randomValue.x;
    float radial = sqrt(max(1.0 - z * z, 0.0));
    float angle = _Math_Tau * randomValue.y;
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return float3(radial * cosineValue, radial * sineValue, z);
}
""",
            "Rand.Hash2",
            "Math.Tau"),

        F("InUnitDisk",
            ["float2 Rand.InUnitDisk(float2 seed)"],
            Docs.Function("Returns a position uniformly distributed inside a unit disk.", range: "Radius below 1", equivalent: "sqrt(randomRadius) * Direction2(randomAngle)", warning: "Using a linear random radius clusters positions near the center; sqrt produces uniform area density.", example: "float2 offset = Rand.InUnitDisk(seed);"),
            """
float2 _Rand_InUnitDisk(float2 seed)
{
    float2 randomValue = _Rand_Hash2(seed);
    float radius = sqrt(randomValue.x);
    float angle = _Math_Tau * randomValue.y;
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return float2(cosineValue, sineValue) * radius;
}
""",
            "Rand.Hash2",
            "Math.Tau"),

        F("InUnitSphere",
            ["float3 Rand.InUnitSphere(float3 seed)"],
            Docs.Function("Returns a position uniformly distributed inside a unit sphere.", range: "Radius below 1", equivalent: "cuberoot(randomRadius) * Rand.Direction3(seed.xy)", warning: "A linear radius clusters positions near the center; cube root produces uniform volume density.", example: "float3 offset = Rand.InUnitSphere(seed);"),
            """
float3 _Rand_InUnitSphere(float3 seed)
{
    float3 direction = _Rand_Direction3(seed.xy);
    float radius = pow(_Rand_Hash(seed), 0.3333333333333333);
    return direction * radius;
}
""",
            "Rand.Direction3",
            "Rand.Hash"),

        F("Gaussian",
            ["float Rand.Gaussian(float2 seed)"],
            Docs.Function("Returns one standard normal value using Box-Muller.", equivalent: "sqrt(-2 log(randomValue.x)) * cos(Math.Tau * randomValue.y)", warning: "The distribution is unbounded; large values are rare but valid.", example: "float variation = Rand.Gaussian(seed);", facts: [ Docs.Info("Mean", "0"), Docs.Info("Deviation", "1") ]),
            """
float _Rand_Gaussian(float2 seed)
{
    float2 randomValue = _Rand_Hash2(seed);
    float radius = sqrt(-2.0 * log(max(randomValue.x, 1e-7)));
    return radius * cos(_Math_Tau * randomValue.y);
}
""",
            "Rand.Hash2",
            "Math.Tau"),

        F("Gaussian2",
            ["float2 Rand.Gaussian2(float2 seed)"],
            Docs.Function("Returns both standard normal values produced by Box-Muller.", equivalent: "radius * float2(cos(angle), sin(angle))", warning: "The distribution is unbounded; large values are rare but valid.", example: "float2 variation = Rand.Gaussian2(seed);", facts: [ Docs.Info("Mean", "0"), Docs.Info("Deviation", "1") ]),
            """
float2 _Rand_Gaussian2(float2 seed)
{
    float2 randomValue = _Rand_Hash2(seed);
    float radius = sqrt(-2.0 * log(max(randomValue.x, 1e-7)));
    float angle = _Math_Tau * randomValue.y;
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return radius * float2(cosineValue, sineValue);
}
""",
            "Rand.Hash2",
            "Math.Tau"),

        F("Dither",
            ["float Rand.Dither(float2 pixelPosition)"],
            Docs.Function("Returns interleaved gradient noise for reducing visible quantization bands.", range: "0 to below 1", equivalent: "Interleaved gradient noise hash.", warning: "Use pixel coordinates, not normalized UVs, or the pattern will scale with resolution.", example: "rgb += (Rand.Dither(pos.xy) - 0.5) / 255.0;"),
            """
float _Rand_Dither(float2 pixelPosition)
{
    return frac(52.9829189 * frac(dot(pixelPosition, float2(0.06711056, 0.00583715))));
}
""")
    });

    static HlsxStandardLibrarySymbol F(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}
