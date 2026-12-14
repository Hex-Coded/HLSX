using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxAaAndMathFinalApiTests
{
    [Fact]
    public void AaNamespace_ExposesFinalOverloadFamilies()
    {
        AssertSignatures("AA.Fill", "float AA.Fill(float distance)", "float AA.Fill(float distance, float softness)");
        AssertSignatures("AA.Stroke", "float AA.Stroke(float distance, float width)", "float AA.Stroke(float distance, float width, float softness)");
        AssertSignatures("AA.Outline", "float AA.Outline(float distance, float width)", "float AA.Outline(float distance, float width, float softness)");
        AssertSignatures("AA.Step", "float AA.Step(float edge, float value)", "float AA.Step(float edge, float value, float softness)");
        AssertSignatures("AA.InnerOutline", "float AA.InnerOutline(float distance, float width)", "float AA.InnerOutline(float distance, float width, float softness)");
        AssertSignatures("AA.Softness", "float AA.Softness(float value)");
        Assert.True(HlsxStandardLibraryRegistry.IsKnownNamespace("AA"));
    }

    [Fact]
    public void MathNamespace_ExposesParityAndUtilityFamilies()
    {
        AssertSignatures("Math.IsEven", "bool Math.IsEven(int value)", "bool Math.IsEven(uint value)", "bool Math.IsEven(float value)");
        AssertSignatures("Math.IsOdd", "bool Math.IsOdd(int value)", "bool Math.IsOdd(uint value)", "bool Math.IsOdd(float value)");
        AssertSignatures("Math.IsPowerOfTwo", "bool Math.IsPowerOfTwo(uint value)");
        AssertSignatures("Math.NextPowerOfTwo", "uint Math.NextPowerOfTwo(uint value)");
        AssertSignatures("Math.WrapIndex", "int Math.WrapIndex(int index, int count)");
        AssertSignatures("Math.Snap", "float Math.Snap(float value, float stepSize)", "float2 Math.Snap(float2 value, float stepSize)", "float3 Math.Snap(float3 value, float stepSize)", "float4 Math.Snap(float4 value, float stepSize)");
        AssertSignatures("Math.SignedPow", "float Math.SignedPow(float value, float power)");
        AssertSignatures("Math.RemapClamped", "float Math.RemapClamped(float x, float inMin, float inMax, float outMin, float outMax)");
        AssertSignatures("Math.SafeDiv", "float Math.SafeDiv(float a, float b)", "float Math.SafeDiv(float a, float b, float fallback)", "float2 Math.SafeDiv(float2 a, float2 b)", "float2 Math.SafeDiv(float2 a, float2 b, float2 fallback)", "float3 Math.SafeDiv(float3 a, float3 b)", "float3 Math.SafeDiv(float3 a, float3 b, float3 fallback)", "float4 Math.SafeDiv(float4 a, float4 b)", "float4 Math.SafeDiv(float4 a, float4 b, float4 fallback)");
    }

    [Fact]
    public void RepeatAndPingPong_DegenerateLengthsUseExactZeroValidityMask()
    {
        HlsxStandardLibrarySymbol repeat = HlsxStandardLibraryRegistry.ByPath["Math.Repeat"];
        HlsxStandardLibrarySymbol pingPong = HlsxStandardLibraryRegistry.ByPath["Math.PingPong"];

        Assert.Contains("float valid = step(_Math_Epsilon, absLength);", repeat.Hlsl, StringComparison.Ordinal);
        Assert.Contains("return wrapped * valid;", repeat.Hlsl, StringComparison.Ordinal);
        Assert.Contains("float valid = step(_Math_Epsilon, absLength);", pingPong.Hlsl, StringComparison.Ordinal);
        Assert.Contains("* valid;", pingPong.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("max(abs(length), _Math_Epsilon)", repeat.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("max(abs(length), _Math_Epsilon)", pingPong.Hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void Transform_RewritesAaAndMathCalls()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float d = length(pos.xy) - 0.5;
    float fill = AA.Fill(d);
    float parity = Math.IsOdd(floor(pos.x)) ? 1.0 : 0.0;
    return float4(fill, parity, 0.0, 1.0);
}
""";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.DoesNotContain("AA.Fill", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Math.IsOdd", rewritten, StringComparison.Ordinal);
    }

    static void AssertSignatures(string path, params string[] expected)
    {
        Assert.True(HlsxStandardLibraryRegistry.ByPath.TryGetValue(path, out HlsxStandardLibrarySymbol? symbol), $"Missing standard-library symbol: {path}");
        Assert.NotNull(symbol);
        Assert.Equal(expected, symbol!.Signatures.ToArray());
    }
}
