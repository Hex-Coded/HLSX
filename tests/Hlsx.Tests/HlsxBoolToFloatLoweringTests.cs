using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxBoolToFloatLoweringTests
{
    [Fact]
    public void StandardLibraryRewrite_ExplicitlyCastsBoolReturningInitializerAssignedToFloat()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float isOdd = Math.IsOdd(pos.x);
    float isEven = Math.IsEven(pos.y);
    float isPowerOfTwo = Math.IsPowerOfTwo(8u);
    return float4(isOdd, isEven, isPowerOfTwo, 1.0);
}
""";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.Contains("float isOdd = float(_Math_IsOdd(pos.x));", rewritten, StringComparison.Ordinal);
        Assert.Contains("float isEven = float(_Math_IsEven(pos.y));", rewritten, StringComparison.Ordinal);
        Assert.Contains("float isPowerOfTwo = float(_Math_IsPowerOfTwo(8u));", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void StandardLibraryRewrite_PreservesBooleanDestinationAndCondition()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    bool isOdd = Math.IsOdd(pos.x);
    if(Math.IsEven(pos.y))
        return float4(isOdd ? 1.0 : 0.0, 0.0, 0.0, 1.0);
    return float4(0.0, 0.0, 0.0, 1.0);
}
""";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.Contains("bool isOdd = _Math_IsOdd(pos.x);", rewritten, StringComparison.Ordinal);
        Assert.Contains("if(_Math_IsEven(pos.y))", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("bool isOdd = float(", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("if(float(", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalizer_IgnoresCommentsStringsCharactersAndPreprocessorDirectives()
    {
        const string source = """
// float fakeLine = _Math_IsOdd(1.0);
#define FAKE_FLOAT float macroValue = _Math_IsOdd(2.0)
static const char* text = "float fakeString = _Math_IsOdd(3.0);";
char marker = 'x';
float realValue = _Math_IsOdd(/* keep argument note */ 4.0); // keep trailing comment
""";

        string normalized = HlsxBoolToFloatNormalizer.Normalize(source);

        Assert.Contains("// float fakeLine = _Math_IsOdd(1.0);", normalized, StringComparison.Ordinal);
        Assert.Contains("#define FAKE_FLOAT float macroValue = _Math_IsOdd(2.0)", normalized, StringComparison.Ordinal);
        Assert.Contains("\"float fakeString = _Math_IsOdd(3.0);\"", normalized, StringComparison.Ordinal);
        Assert.Contains("float realValue = float(_Math_IsOdd(/* keep argument note */ 4.0)); // keep trailing comment", normalized, StringComparison.Ordinal);
    }

    [Fact]
    public void Normalizer_PreservesExplicitParenthesesAroundBoolCall()
    {
        const string source = "float value = (_Math_IsOdd(5.0));";

        string normalized = HlsxBoolToFloatNormalizer.Normalize(source);

        Assert.Equal("float value = float((_Math_IsOdd(5.0)));", normalized);
    }

    [Fact]
    public void Normalizer_DoesNotCastAlreadyNumericConditionalExpression()
    {
        const string source = "float value = _Math_IsOdd(5.0) ? 1.0 : 0.0;";

        Assert.Equal(source, HlsxBoolToFloatNormalizer.Normalize(source));
    }
}
