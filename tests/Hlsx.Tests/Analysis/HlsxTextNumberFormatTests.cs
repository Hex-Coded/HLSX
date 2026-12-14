using Hlsx.Language.Text;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxTextNumberFormatTests
{
    [Theory]
    [InlineData("0", 57.0f, "57")]
    [InlineData("00", 7.0f, "07")]
    [InlineData("0.0", 8.25f, "8.3")]
    [InlineData("0.00", -1.125f, "-1.13")]
    [InlineData("0'%'", 99.0f, "99%")]
    [InlineData("'RAM '0.0' GB'", 8.25f, "RAM 8.3 GB")]
    [InlineData("0.00", -0.001f, "0.00")]
    [InlineData("0", 9_999_999f, "9999999")]
    [InlineData("0", 10_000_000f, "--")]
    [InlineData("0000000", -1f, "-0000001")]
    [InlineData("0.000", 0.0625f, "0.063")]
    [InlineData("00.00", 0f, "00.00")]
    [InlineData("0", -0.5f, "-1")]
    [InlineData("0.00", 100_000f, "--")]
    [InlineData("0", 8_388_609f, "8388609")]
    [InlineData("0.00", -0.004f, "0.00")]
    public void BoundedFormatsHavePredictableRenderingText(string format, float value, string expected)
    {
        Assert.True(HlsxTextNumberFormat.TryParse(format, out HlsxTextNumberFormat? parsed));
        Assert.Equal(expected, parsed!.FormatReference(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0.")]
    [InlineData("0.0000")]
    [InlineData("00000000")]
    [InlineData("0,000")]
    [InlineData("0%")]
    [InlineData("0'unterminated")]
    public void UnsupportedFormatsAreNotSilentlyInterpreted(string format)
    {
        Assert.False(HlsxTextNumberFormat.TryParse(format, out _));
    }

    [Fact]
    public void NonFiniteValuesHaveAnExplicitDisplayFallback()
    {
        Assert.True(HlsxTextNumberFormat.TryParse("0", out HlsxTextNumberFormat? parsed));
        Assert.Equal("--", parsed!.FormatReference(float.NaN));
        Assert.Equal("--", parsed.FormatReference(float.PositiveInfinity));
        Assert.Equal("--", parsed.FormatReference(float.NegativeInfinity));
    }
}
