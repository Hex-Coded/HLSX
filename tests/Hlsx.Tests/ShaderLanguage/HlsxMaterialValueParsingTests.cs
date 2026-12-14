using System.Numerics;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Language.Tests.ShaderLanguage;

public sealed class HlsxMaterialValueParsingTests
{
    [Theory]
    [InlineData("float2", "float2(1, 2)", 2, 1f, 2f, 0f, 0f)]
    [InlineData(" HALF3 ", "half3(-1.5F, 2e1, 3)", 3, -1.5f, 20f, 3f, 0f)]
    [InlineData("float4", "0.25f", 4, 0.25f, 0.25f, 0.25f, 0.25f)]
    [InlineData("int2", "-2", 2, -2f, -2f, 0f, 0f)]
    [InlineData("int3", "int3(1, 2, 3)", 3, 1f, 2f, 3f, 0f)]
    [InlineData("int4", "int4(1, 2, 3, 4)", 4, 1f, 2f, 3f, 4f)]
    [InlineData("float2", "float2(1, , 2,)", 2, 1f, 2f, 0f, 0f)]
    public void VectorInitializersPreserveComponentAndScalarConversion(string type, string expression, int dimension, float x, float y, float z, float w)
    {
        Assert.True(HlslValueParser.TryParseInitializer(type, expression, out object? value));
        switch(dimension)
        {
            case 2:
                Assert.Equal(new Vector2(x, y), Assert.IsType<Vector2>(value));
                break;
            case 3:
                Assert.Equal(new Vector3(x, y, z), Assert.IsType<Vector3>(value));
                break;
            case 4:
                Assert.Equal(new Vector4(x, y, z, w), Assert.IsType<Vector4>(value));
                break;
        }
    }

    [Theory]
    [InlineData("int2", "1.25")]
    [InlineData("float2", "float2(1)")]
    [InlineData("float3", "float3(1, 2, 3, 4)")]
    [InlineData("int4", "int4(1, bad, 3, 4)")]
    [InlineData("float2", "float2( , )")]
    [InlineData("float3", "float3(1, 2, 3")]
    public void InvalidVectorInitializersDoNotReturnPartialValues(string type, string expression)
    {
        Assert.False(HlslValueParser.TryParseInitializer(type, expression, out object? value));
        Assert.Null(value);
    }

    [Fact]
    public void ScalarParsingPreservesInvariantConversions()
    {
        Assert.True(HlslValueParser.TryParseFloat(" 1.25F ", out float scalar));
        Assert.Equal(1.25f, scalar);
        Assert.True(HlslValueParser.TryParseInt(" -12 ", out int number));
        Assert.Equal(-12, number);
        Assert.True(HlslValueParser.TryParseBool(" TrUe ", out bool enabled));
        Assert.True(enabled);
        Assert.False(HlslValueParser.TryParseBool("1", out _));
        Assert.Equal(0, Assert.IsType<int>(HlslValueParser.ParseDefaultValue("uint", "-4")));
        Assert.Equal(false, Assert.IsType<bool>(HlslValueParser.ParseDefaultValue("bool", "0.25")));
        Assert.Equal(Vector2.Zero, Assert.IsType<Vector2>(HlslValueParser.ParseDefaultValue("float2", "invalid")));
    }

    [Fact]
    public void ApplyingDefaultsPreservesAutomaticAndUncoercibleValues()
    {
        const string source = """
cbuffer Params : register(b0)
{
    float2 offset = float2(2, 3);
    float automaticValue = 5;
    string caption = "caption";
};
""";
        List<ShaderParameter> parameters =
        [
            new() { Name = "offset", Type = "float2", Value = Vector2.Zero },
            new() { Name = "automaticValue", Type = "float", Value = 9f, IsAutomatic = true },
            new() { Name = "caption", Type = "float", Value = 7f }
        ];

        ShaderDefaultsParser.ApplyToReflectedParameters(parameters, ShaderDefaultsParser.ParseCBufferB0(source));
        Assert.Equal(new Vector2(2, 3), Assert.IsType<Vector2>(parameters[0].Value));
        Assert.Equal(9f, Assert.IsType<float>(parameters[1].Value));
        Assert.Equal(7f, Assert.IsType<float>(parameters[2].Value));
    }
}
