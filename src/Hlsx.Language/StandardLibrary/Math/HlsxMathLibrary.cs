using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;
using Docs = Hlsx.Language.StandardLibrary.HlsxStandardLibraryDocumentation;
namespace Hlsx.Language.StandardLibrary.Math;
public static class HlsxMathLibrary
{
    const string Namespace = "Math";
    public static IReadOnlyList<HlsxStandardLibrarySymbol> Symbols { get; } = HlsxCollectionSnapshot.Freeze(new HlsxStandardLibrarySymbol[]
    {
        Constant("Pi", "float Math.Pi", Docs.Constant("Pi in radians.", equivalent: "3.14159265358979323846"), "static const float _Math_Pi = 3.14159265358979323846;"),
        Constant("Tau", "float Math.Tau", Docs.Constant("One full turn in radians.", equivalent: "2 * Math.Pi"), "static const float _Math_Tau = 6.28318530717958647692;"),
        Constant("HalfPi", "float Math.HalfPi", Docs.Constant("Half pi in radians.", equivalent: "Math.Pi * 0.5"), "static const float _Math_HalfPi = 1.57079632679489661923;"),
        Constant("QuarterPi", "float Math.QuarterPi", Docs.Constant("Quarter pi in radians.", equivalent: "Math.Pi * 0.25"), "static const float _Math_QuarterPi = 0.78539816339744830962;"),
        Constant("InvPi", "float Math.InvPi", Docs.Constant("Reciprocal of pi.", equivalent: "1.0 / Math.Pi"), "static const float _Math_InvPi = 0.31830988618379067154;"),
        Constant("Deg2Rad", "float Math.Deg2Rad", Docs.Constant("Multiplier from degrees to radians.", equivalent: "Math.Pi / 180.0"), "static const float _Math_Deg2Rad = 0.01745329251994329577;"),
        Constant("Rad2Deg", "float Math.Rad2Deg", Docs.Constant("Multiplier from radians to degrees.", equivalent: "180.0 / Math.Pi"), "static const float _Math_Rad2Deg = 57.2957795130823208768;"),
        Constant("E", "float Math.E", Docs.Constant("Euler's number.", equivalent: "2.71828182845904523536"), "static const float _Math_E = 2.71828182845904523536;"),
        Constant("Phi", "float Math.Phi", Docs.Constant("The golden ratio.", equivalent: "1.61803398874989484820"), "static const float _Math_Phi = 1.61803398874989484820;"),
        Constant("Epsilon", "float Math.Epsilon", Docs.Constant("Small tolerance used by safe helpers.", range: "0.000001", equivalent: "1e-6"), "static const float _Math_Epsilon = 0.000001;"),
        Function(
            "InverseLerp",
            ["float Math.InverseLerp(float a, float b, float x)"],
            Docs.Function("Returns the unclamped position of x between a and b.", equivalent: "(x - a) / (b - a)", warning: "Raw division becomes invalid when a and b are equal; this returns 0 for a degenerate range.", example: "float t = Math.InverseLerp(minValue, maxValue, value);"),
            """
float _Math_InverseLerp(float a, float b, float x)
{
    float d = b - a;
    float valid = step(_Math_Epsilon, abs(d));
    float safeD = lerp(1.0, d, valid);
    return (x - a) * rcp(safeD) * valid;
}
""",
            "Math.Epsilon"),
        Function(
            "Remap",
            ["float Math.Remap(float x, float inMin, float inMax, float outMin, float outMax)"],
            Docs.Function("Maps x from one range into another without clamping.", equivalent: "lerp(outMin, outMax, (x - inMin) / (inMax - inMin))", warning: "A zero-width input range has no valid mapping; this returns outMin.", example: "float hue = Math.Remap(value, 0.0, 100.0, 0.0, 1.0);"),
            """
float _Math_Remap(float x, float inMin, float inMax, float outMin, float outMax)
{
    return lerp(outMin, outMax, _Math_InverseLerp(inMin, inMax, x));
}
""",
            "Math.InverseLerp"),
        Function(
            "RemapClamped",
            ["float Math.RemapClamped(float x, float inMin, float inMax, float outMin, float outMax)"],
            Docs.Function(
                "Maps x from one range into another and clamps the normalized input position to 0..1.",
                equivalent: "lerp(outMin, outMax, saturate((x - inMin) / (inMax - inMin)))",
                warning: "A zero-width input range has no valid mapping; this returns outMin, matching Math.Remap's degenerate-range behavior.",
                example: "float glow = Math.RemapClamped(usage, 0.3, 0.8, 0.0, 1.0);"),
            """
float _Math_RemapClamped(float x, float inMin, float inMax, float outMin, float outMax)
{
    return lerp(outMin, outMax, saturate(_Math_InverseLerp(inMin, inMax, x)));
}
""",
            "Math.InverseLerp"),
        Function(
            "Repeat",
            ["float Math.Repeat(float x, float length)"],
            Docs.Function("Wraps x into a repeating 0..length interval.", range: "0 to abs(length)", equivalent: "x - floor(x / length) * length", warning: "Raw fmod keeps the sign of x and behaves differently for negative values. When abs(length) is below Math.Epsilon, Repeat returns exactly 0.", example: "float wrapped = Math.Repeat(Time, 2.0);"),
            """
float _Math_Repeat(float x, float length)
{
    float absLength = abs(length);
    float valid = step(_Math_Epsilon, absLength);
    float safeLength = lerp(1.0, absLength, valid);
    float wrapped = x - floor(x * rcp(safeLength)) * safeLength;
    return wrapped * valid;
}
""",
            "Math.Epsilon"),
        Function(
            "PingPong",
            ["float Math.PingPong(float x, float length)"],
            Docs.Function("Repeats x forward and backward between 0 and length.", range: "0 to abs(length)", equivalent: "length - abs(Repeat(x, length * 2) - length)", warning: "When abs(length) is below Math.Epsilon, PingPong returns exactly 0.", example: "float sweep = Math.PingPong(Time, 1.0);"),
            """
float _Math_PingPong(float x, float length)
{
    float absLength = abs(length);
    float valid = step(_Math_Epsilon, absLength);
    float safeLength = lerp(1.0, absLength, valid);
    float t = _Math_Repeat(x, safeLength * 2.0);
    return (safeLength - abs(t - safeLength)) * valid;
}
""",
            "Math.Epsilon",
            "Math.Repeat"),
        Function(
            "SafeDiv",
            [
                "float Math.SafeDiv(float a, float b)",
                "float Math.SafeDiv(float a, float b, float fallback)",
                "float2 Math.SafeDiv(float2 a, float2 b)",
                "float2 Math.SafeDiv(float2 a, float2 b, float2 fallback)",
                "float3 Math.SafeDiv(float3 a, float3 b)",
                "float3 Math.SafeDiv(float3 a, float3 b, float3 fallback)",
                "float4 Math.SafeDiv(float4 a, float4 b)",
                "float4 Math.SafeDiv(float4 a, float4 b, float4 fallback)"
            ],
            Docs.Function(
                "Divides a by b and uses fallback when a denominator is too close to zero. Vector overloads operate component by component.",
                equivalent: "a / b",
                warning: "Raw division by zero produces infinity or NaN, which can spread through the entire pixel result. Each vector component independently falls back when its denominator magnitude is below Math.Epsilon.",
                example: "float2 ratio = Math.SafeDiv(size, resolution, float2(0.0, 0.0));",
                facts:
                [
                    Docs.Positive("Default fallback", "Zero"),
                    Docs.Info("Vector behavior", "Component-wise"),
                    Docs.Info("Implementation", "Branchless")
                ]),
            """
float _Math_SafeDiv(float a, float b, float fallback)
{
    float valid = step(_Math_Epsilon, abs(b));
    float safeB = lerp(1.0, b, valid);
    return lerp(fallback, a * rcp(safeB), valid);
}
float2 _Math_SafeDiv(float2 a, float2 b, float2 fallback)
{
    float2 valid = step(float2(_Math_Epsilon, _Math_Epsilon), abs(b));
    float2 safeB = lerp(float2(1.0, 1.0), b, valid);
    return lerp(fallback, a * rcp(safeB), valid);
}
float3 _Math_SafeDiv(float3 a, float3 b, float3 fallback)
{
    float3 valid = step(float3(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon), abs(b));
    float3 safeB = lerp(float3(1.0, 1.0, 1.0), b, valid);
    return lerp(fallback, a * rcp(safeB), valid);
}
float4 _Math_SafeDiv(float4 a, float4 b, float4 fallback)
{
    float4 valid = step(float4(_Math_Epsilon, _Math_Epsilon, _Math_Epsilon, _Math_Epsilon), abs(b));
    float4 safeB = lerp(float4(1.0, 1.0, 1.0, 1.0), b, valid);
    return lerp(fallback, a * rcp(safeB), valid);
}
float _Math_SafeDiv(float a, float b)
{
    return _Math_SafeDiv(a, b, 0.0);
}
float2 _Math_SafeDiv(float2 a, float2 b)
{
    return _Math_SafeDiv(a, b, float2(0.0, 0.0));
}
float3 _Math_SafeDiv(float3 a, float3 b)
{
    return _Math_SafeDiv(a, b, float3(0.0, 0.0, 0.0));
}
float4 _Math_SafeDiv(float4 a, float4 b)
{
    return _Math_SafeDiv(a, b, float4(0.0, 0.0, 0.0, 0.0));
}
""",
            "Math.Epsilon"),
        Function(
            "SafeNormalize",
            [
                "float2 Math.SafeNormalize(float2 value)",
                "float3 Math.SafeNormalize(float3 value)",
                "float4 Math.SafeNormalize(float4 value)",
                "float2 Math.SafeNormalize(float2 value, float2 fallback)",
                "float3 Math.SafeNormalize(float3 value, float3 fallback)",
                "float4 Math.SafeNormalize(float4 value, float4 fallback)"
            ],
            Docs.Function(
                "Returns a unit vector, or a fallback when the vector is too short.",
                equivalent: "normalize(value)",
                warning: "normalize(0) can produce NaN. This checks squared length before applying rsqrt.",
                example: "float2 direction = Math.SafeNormalize(offset, float2(0.0, 1.0));",
                facts:
                [
                    Docs.Positive("Default fallback", "Zero vector"),
                    Docs.Info("Implementation", "Branchless dot + rsqrt")
                ]),
            """
float2 _Math_SafeNormalize(float2 value, float2 fallback)
{
    float lengthSq = dot(value, value);
    float epsilonSq = _Math_Epsilon * _Math_Epsilon;
    float valid = step(epsilonSq, lengthSq);
    return lerp(fallback, value * rsqrt(max(lengthSq, epsilonSq)), valid);
}
float3 _Math_SafeNormalize(float3 value, float3 fallback)
{
    float lengthSq = dot(value, value);
    float epsilonSq = _Math_Epsilon * _Math_Epsilon;
    float valid = step(epsilonSq, lengthSq);
    return lerp(fallback, value * rsqrt(max(lengthSq, epsilonSq)), valid);
}
float4 _Math_SafeNormalize(float4 value, float4 fallback)
{
    float lengthSq = dot(value, value);
    float epsilonSq = _Math_Epsilon * _Math_Epsilon;
    float valid = step(epsilonSq, lengthSq);
    return lerp(fallback, value * rsqrt(max(lengthSq, epsilonSq)), valid);
}
float2 _Math_SafeNormalize(float2 value)
{
    return _Math_SafeNormalize(value, float2(0.0, 0.0));
}
float3 _Math_SafeNormalize(float3 value)
{
    return _Math_SafeNormalize(value, float3(0.0, 0.0, 0.0));
}
float4 _Math_SafeNormalize(float4 value)
{
    return _Math_SafeNormalize(value, float4(0.0, 0.0, 0.0, 0.0));
}
""",
            "Math.Epsilon"),
        Function(
            "AlmostZero",
            [
                "bool Math.AlmostZero(float value)",
                "bool Math.AlmostZero(float value, float tolerance)"
            ],
            Docs.Function(
                "Returns true when value is within a tolerance of zero.",
                equivalent: "abs(value) <= tolerance",
                warning: "The default overload uses Math.Epsilon. Explicit tolerance is converted to its absolute value.",
                example: "bool settled = Math.AlmostZero(velocity, 0.0001);",
                facts:
                [
                    Docs.Positive("Default tolerance", "Math.Epsilon"),
                    Docs.Info("Custom tolerance", "Optional final parameter")
                ]),
            """
bool _Math_AlmostZero(float value, float tolerance)
{
    return abs(value) <= abs(tolerance);
}
bool _Math_AlmostZero(float value)
{
    return _Math_AlmostZero(value, _Math_Epsilon);
}
""",
            "Math.Epsilon"),
        Function(
            "AlmostEqual",
            [
                "bool Math.AlmostEqual(float a, float b)",
                "bool Math.AlmostEqual(float a, float b, float tolerance)"
            ],
            Docs.Function(
                "Returns true when two scalars differ by at most a tolerance.",
                equivalent: "abs(a - b) <= tolerance",
                warning: "Exact float equality is fragile after arithmetic. The default overload uses Math.Epsilon.",
                example: "bool settled = Math.AlmostEqual(current, target, 0.0001);",
                facts:
                [
                    Docs.Positive("Default tolerance", "Math.Epsilon"),
                    Docs.Info("Custom tolerance", "Optional final parameter")
                ]),
            """
bool _Math_AlmostEqual(float a, float b, float tolerance)
{
    return abs(a - b) <= abs(tolerance);
}
bool _Math_AlmostEqual(float a, float b)
{
    return _Math_AlmostEqual(a, b, _Math_Epsilon);
}
""",
            "Math.Epsilon"),
        Function(
            "Rotate",
            [
                "float2 Math.Rotate(float2 value, float angle)",
                "float2 Math.Rotate(float2 value, float angle, float2 center)"
            ],
            Docs.Function(
                "Rotates a 2D value around the origin or an optional center.",
                equivalent: "Apply a 2x2 sine/cosine rotation matrix.",
                warning: "angle is measured in radians. The optional center is appended last to preserve the common overload prefix.",
                example: "uv = Math.Rotate(uv, rotation, 0.5);",
                facts:
                [
                    Docs.Info("Angle", "Radians"),
                    Docs.Positive("Default center", "Origin")
                ]),
            """
float2 _Math_Rotate(float2 value, float angle)
{
    float sineValue;
    float cosineValue;
    sincos(angle, sineValue, cosineValue);
    return float2(cosineValue * value.x - sineValue * value.y, sineValue * value.x + cosineValue * value.y);
}
float2 _Math_Rotate(float2 value, float angle, float2 center)
{
    return _Math_Rotate(value - center, angle) + center;
}
"""),
        Function(
            "Band",
            ["float Math.Band(float x, float center, float halfWidth, float softness)"],
            Docs.Function("Creates a soft band centered around a scalar position.", range: "0 to 1", equivalent: "1 - smoothstep(halfWidth, halfWidth + softness, abs(x - center))", warning: "Zero softness creates an invalid smoothstep edge pair; it is raised to Math.Epsilon.", example: "float ring = Math.Band(radius, 0.35, 0.02, 0.005);"),
            """
float _Math_Band(float x, float center, float halfWidth, float softness)
{
    float width = max(abs(halfWidth), 0.0);
    float edge = max(abs(softness), _Math_Epsilon);
    return 1.0 - smoothstep(width, width + edge, abs(x - center));
}
""",
            "Math.Epsilon"),
        Function(
            "Pulse",
            ["float Math.Pulse(float x, float start, float end, float softness)"],
            Docs.Function("Creates a soft rectangular pulse between two scalar positions.", range: "0 to 1", equivalent: "A rising smoothstep multiplied by a falling smoothstep.", warning: "Reversed start/end values are normalized automatically; zero softness is raised to Math.Epsilon.", example: "float segment = Math.Pulse(uv.x, 0.25, 0.75, 0.01);"),
            """
float _Math_Pulse(float x, float start, float end, float softness)
{
    float lo = min(start, end);
    float hi = max(start, end);
    float edge = max(abs(softness), _Math_Epsilon);
    float rising = smoothstep(lo, lo + edge, x);
    float falling = 1.0 - smoothstep(hi - edge, hi, x);
    return saturate(rising * falling);
}
""",
            "Math.Epsilon"),
        Function(
            "IsEven",
            [
                "bool Math.IsEven(int value)",
                "bool Math.IsEven(uint value)",
                "bool Math.IsEven(float value)"
            ],
            Docs.Function("Returns true when the supplied integer or integer-valued scalar is even.", equivalent: "The least-significant integer bit is zero.", warning: "The float overload applies floor before testing parity.", example: "bool alternate = Math.IsEven(cellIndex);"),
            """
bool _Math_IsEven(int value)
{
    return (value & 1) == 0;
}
bool _Math_IsEven(uint value)
{
    return (value & 1u) == 0u;
}
bool _Math_IsEven(float value)
{
    return fmod(abs(floor(value)), 2.0) < 1.0;
}
"""),
        Function(
            "IsOdd",
            [
                "bool Math.IsOdd(int value)",
                "bool Math.IsOdd(uint value)",
                "bool Math.IsOdd(float value)"
            ],
            Docs.Function("Returns true when the supplied integer or integer-valued scalar is odd.", equivalent: "The least-significant integer bit is one.", warning: "The float overload applies floor before testing parity.", example: "bool alternate = Math.IsOdd(cellIndex);"),
            """
bool _Math_IsOdd(int value)
{
    return (value & 1) != 0;
}
bool _Math_IsOdd(uint value)
{
    return (value & 1u) != 0u;
}
bool _Math_IsOdd(float value)
{
    return fmod(abs(floor(value)), 2.0) >= 1.0;
}
"""),
        Function(
            "IsPowerOfTwo",
            ["bool Math.IsPowerOfTwo(uint value)"],
            Docs.Function("Returns true when a nonzero unsigned integer contains exactly one set bit.", equivalent: "value != 0 && (value & (value - 1)) == 0", example: "bool exactMipSize = Math.IsPowerOfTwo(textureWidth);"),
            """
bool _Math_IsPowerOfTwo(uint value)
{
    return value != 0u && (value & (value - 1u)) == 0u;
}
"""),
        Function(
            "NextPowerOfTwo",
            ["uint Math.NextPowerOfTwo(uint value)"],
            Docs.Function("Returns the smallest power of two greater than or equal to value.", range: "1 through 2147483648; returns 0 on unsigned overflow", equivalent: "Clamp to at least 1, smear the highest set bit downward, then add 1.", warning: "A zero input returns 1.", example: "uint paddedCount = Math.NextPowerOfTwo(itemCount);"),
            """
uint _Math_NextPowerOfTwo(uint value)
{
    uint expanded = max(value, 1u) - 1u;
    expanded |= expanded >> 1u;
    expanded |= expanded >> 2u;
    expanded |= expanded >> 4u;
    expanded |= expanded >> 8u;
    expanded |= expanded >> 16u;
    return expanded + 1u;
}
"""),
        Function(
            "WrapIndex",
            ["int Math.WrapIndex(int index, int count)"],
            Docs.Function("Wraps a signed index into the valid range for a positive item count.", range: "0 through count - 1; returns 0 when count is not positive", equivalent: "((index % count) + count) % count", example: "int wrappedIndex = Math.WrapIndex(index, itemCount);"),
            """
int _Math_WrapIndex(int index, int count)
{
    int safeCount = max(count, 1);
    int wrapped = index % safeCount;
    return wrapped - min(sign(wrapped), 0) * safeCount;
}
"""),
        Function(
            "Snap",
            [
                "float Math.Snap(float value, float stepSize)",
                "float2 Math.Snap(float2 value, float stepSize)",
                "float3 Math.Snap(float3 value, float stepSize)",
                "float4 Math.Snap(float4 value, float stepSize)"
            ],
            Docs.Function("Rounds a scalar or vector to the nearest multiple of stepSize.", equivalent: "round(value / stepSize) * stepSize", warning: "A step size near zero leaves the input unchanged.", example: "float2 snappedUv = Math.Snap(uv, 0.125);"),
            """
float _Math_Snap(float value, float stepSize)
{
    float safeStep = abs(stepSize);
    float applySnap = 1.0 - step(safeStep, _Math_Epsilon);
    float safeDivisor = lerp(1.0, safeStep, applySnap);
    float snapped = round(value / safeDivisor) * safeStep;
    return lerp(value, snapped, applySnap);
}
float2 _Math_Snap(float2 value, float stepSize)
{
    float safeStep = abs(stepSize);
    float applySnap = 1.0 - step(safeStep, _Math_Epsilon);
    float safeDivisor = lerp(1.0, safeStep, applySnap);
    float2 snapped = round(value / safeDivisor) * safeStep;
    return lerp(value, snapped, applySnap);
}
float3 _Math_Snap(float3 value, float stepSize)
{
    float safeStep = abs(stepSize);
    float applySnap = 1.0 - step(safeStep, _Math_Epsilon);
    float safeDivisor = lerp(1.0, safeStep, applySnap);
    float3 snapped = round(value / safeDivisor) * safeStep;
    return lerp(value, snapped, applySnap);
}
float4 _Math_Snap(float4 value, float stepSize)
{
    float safeStep = abs(stepSize);
    float applySnap = 1.0 - step(safeStep, _Math_Epsilon);
    float safeDivisor = lerp(1.0, safeStep, applySnap);
    float4 snapped = round(value / safeDivisor) * safeStep;
    return lerp(value, snapped, applySnap);
}
""",
            "Math.Epsilon"),
        Function(
            "SignedPow",
            ["float Math.SignedPow(float value, float power)"],
            Docs.Function("Raises the magnitude to a power while preserving the original sign.", equivalent: "sign(value) * pow(abs(value), power)", warning: "Negative powers at zero remain undefined, matching pow.", example: "float shaped = Math.SignedPow(inputValue, 0.5);"),
            """
float _Math_SignedPow(float value, float power)
{
    return sign(value) * pow(abs(value), power);
}
""")
    });
    static HlsxStandardLibrarySymbol Constant(string name, string signature, HlsxDocumentation documentation, string hlsl) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Constant, [signature], documentation, hlsl);
    static HlsxStandardLibrarySymbol Function(string name, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies) => new(Namespace, name, HlsxStandardLibrarySymbolKind.Function, signatures, documentation, hlsl, dependencies);
}

