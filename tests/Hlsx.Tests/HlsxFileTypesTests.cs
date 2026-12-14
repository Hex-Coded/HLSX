using Hlsx.Language.Files;
using Xunit;

namespace Hlsx.Language.Tests.Files;

public sealed class HlsxFileTypesTests
{
    [Theory]
    [InlineData("test.hlsx")]
    [InlineData("test.HLSX")]
    [InlineData(@"C:\Shaders\test.hlsx")]
    [InlineData("Assets/Hlsx/Sources/test.hlsx")]
    public void IsHlsxFile_AcceptsHlsxPaths(string path)
    {
        Assert.True(HlsxFileTypes.IsHlsxFile(path));
    }

    [Theory]
    [InlineData("test.hlsl")]
    [InlineData("test.HLSL")]
    [InlineData(@"C:\Shaders\test.hlsl")]
    [InlineData("Assets/Hlsx/Sources/test.hlsl")]
    public void IsHlslFile_AcceptsHlslPaths(string path)
    {
        Assert.True(HlsxFileTypes.IsHlslFile(path));
    }

    [Theory]
    [InlineData("test.hlsx")]
    [InlineData("test.hlsl")]
    [InlineData("test.HLSX")]
    [InlineData("test.HLSL")]
    public void IsShaderTextFile_AcceptsHlsxAndHlsl(string path)
    {
        Assert.True(HlsxFileTypes.IsShaderTextFile(path));
    }

    [Theory]
    [InlineData("test.spj")]
    [InlineData("test.shader")]
    [InlineData("test.txt")]
    [InlineData("")]
    [InlineData(null)]
    public void IsShaderTextFile_RejectsNonShaderTextFiles(string? path)
    {
        Assert.False(HlsxFileTypes.IsShaderTextFile(path));
    }

    [Theory]
    [InlineData("hlsx", ".hlsx")]
    [InlineData(".hlsx", ".hlsx")]
    [InlineData("HLSX", ".hlsx")]
    [InlineData(" hlsl ", ".hlsl")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void NormalizeExtension_NormalizesExtension(string? input, string expected)
    {
        Assert.Equal(expected, HlsxFileTypes.NormalizeExtension(input));
    }

    [Theory]
    [InlineData("test.hlsl", "test.hlsx")]
    [InlineData("test.HLSL", "test.hlsx")]
    [InlineData("test.hlsx", "test.hlsl")]
    [InlineData("test.HLSX", "test.hlsl")]
    public void GetAlternateShaderTextPath_ReturnsSiblingExtension(string path, string expected)
    {
        Assert.Equal(expected, HlsxFileTypes.GetAlternateShaderTextPath(path));
    }

    [Theory]
    [InlineData("test.txt")]
    [InlineData("")]
    [InlineData(null)]
    public void GetAlternateShaderTextPath_RejectsNonShaderPaths(string? path)
    {
        Assert.Null(HlsxFileTypes.GetAlternateShaderTextPath(path));
    }

    [Fact]
    public void PreferredShaderTextExtension_IsHlsx()
    {
        Assert.Equal(".hlsx", HlsxFileTypes.PreferredShaderTextExtension);
    }
}