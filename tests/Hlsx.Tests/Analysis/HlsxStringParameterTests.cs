using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxStringParameterTests
{
    [Theory]
    [InlineData("")]
    [InlineData("  Hello; // /* 世界 */ \"quoted\" \\  ")]
    [InlineData("line 1\r\nline 2\tend")]
    [InlineData("emoji 🚀 \u0000 \u0001")]
    public void FormattedStringDefaultsRoundTripThroughLanguageParser(string value)
    {
        string literal = HlslValueParser.FormatStringLiteral(value);
        Assert.True(HlslValueParser.TryParseInitializer("string", literal, out object? decoded));
        Assert.Equal(value, decoded);
        Assert.DoesNotContain("\n", literal);
        Assert.DoesNotContain("\r", literal);
        Assert.DoesNotContain("\t", literal);
    }

    [Fact]
    public void StringsPreserveAuthoredTextWithoutOccupyingNumericBufferStorage()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float first = 1.0;
    string caption = "  Hello; // /* 世界 */ \"quoted\" \\  "; // [Group(Text)] [Tooltip("Caption")]
    float3 color = float3(1.0, 0.0, 0.0);
    string empty = "";
    string implicitEmpty;
    float last = 2.0;
};
""";
        const string numericOnly = """
cbuffer ShaderParams : register(b0)
{
    float first = 1.0;
    float3 color = float3(1.0, 0.0, 0.0);
    float last = 2.0;
};
""";
        List<HlsxDiagnostic> diagnostics = [];
        List<ShaderParameter> parameters = HlsxSourceParameterReflector.ReflectParameters(source, diagnostics);
        Assert.Empty(diagnostics);
        ShaderParameter caption = Assert.Single(parameters, parameter => parameter.Name == "caption");
        Assert.Equal("string", caption.Type);
        Assert.Equal("  Hello; // /* 世界 */ \"quoted\" \\  ", caption.Value);
        Assert.Equal(0, caption.SizeInBytes);
        Assert.Equal(-1, caption.ByteOffset);
        Assert.Equal("", Assert.Single(parameters, parameter => parameter.Name == "empty").Value);
        Assert.Equal("", Assert.Single(parameters, parameter => parameter.Name == "implicitEmpty").Value);
        Assert.Equal(
            HlsxSourceParameterReflector.ReflectParameters(numericOnly).Select(parameter => (parameter.Name, parameter.ByteOffset, parameter.SizeInBytes)),
            parameters.Where(parameter => parameter.Type != "string").Select(parameter => (parameter.Name, parameter.ByteOffset, parameter.SizeInBytes)));

        ShaderDefaultsParser.ParsedCBufferB0 defaults = ShaderDefaultsParser.ParseCBufferB0(source);
        Assert.Equal(caption.Value, defaults.Defaults["caption"]);
        Assert.Equal("Text", defaults.GroupParams["caption"]);
        Assert.Equal("Caption", defaults.TooltipParams["caption"]);
    }

    [Fact]
    public void StringInitializersAreNotNumericOrArbitraryExpressions()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    string invalid = 42;
    string missing = ;
    string character = 'x';
    string invalidEscape = "\q";
    string aggregate = "A" + "B";
};
""";
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxSourceParameterReflector.ReflectParameters(source, diagnostics);
        Assert.Equal(5, diagnostics.Count(diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidStringInitializer));
        Assert.False(HlslValueParser.TryCoerceToParameterType("string", 42, out _));
        Assert.True(HlslValueParser.TryCoerceToParameterType("string", "edited", out object? updated));
        Assert.Equal("edited", updated);
    }
}
