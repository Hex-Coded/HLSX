using Hlsx.Language.Compilation.WebGl;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxSourcePreparationCleanupTests
{
    [Fact]
    public void SourceEditsPreserveOriginalCoordinatesAndUntouchedSpans()
    {
        const string source = "abc\r\ndef ghi";
        HlsxSourceReplacement[] edits = [new(9, 12, "G"), new(0, 3, "A longer value"), new(5, 8, "")];

        Assert.True(HlsxSourceEditWriter.TryApply(source, edits, out string rewritten));
        Assert.Equal("A longer value\r\n G", rewritten);
        Assert.True(HlsxSourceEditWriter.TryApply(source, [], out string unchanged));
        Assert.Same(source, unchanged);
    }

    [Fact]
    public void SourceEditsPreserveReverseApplicationOrderForEqualPositionInsertions()
    {
        Assert.True(HlsxSourceEditWriter.TryApply("ab", [new(1, 1, "X"), new(1, 1, "Y")], out string rewritten));
        Assert.Equal("aYXb", rewritten);
    }

    [Fact]
    public void SourceEditsRejectOverlapWithoutReturningPartialOutput()
    {
        const string source = "abcdef";
        Assert.False(HlsxSourceEditWriter.TryApply(source, [new(1, 4, "X"), new(3, 5, "Y")], out string rewritten));
        Assert.Same(source, rewritten);
    }

    [Fact]
    public void WebGlLoweringRemovesOnlyUserBufferInitializers()
    {
        const string source = "// cbuffer Fake : register(b0) { float fake = 9; }\r\ncbuffer Params : register(b0)\r\n{\r\n    float first = 1.0; // [Range(0, 2)]\r\n    float second;\r\n    float third = 3.0;\r\n};\r\ncbuffer Other : register(b4) { float other = 4.0; };\r\nfloat localValue = 5.0;";
        string expected = source.Replace("= 1.0", "").Replace("= 3.0", "");

        string rewritten = HlsxWebGlCBufferInitializerLowering.RemoveUserInitializers(source);
        Assert.Equal(expected, rewritten);
        Assert.Same(rewritten, HlsxWebGlCBufferInitializerLowering.RemoveUserInitializers(rewritten));
    }

    [Fact]
    public void GraphicsRewritePreservesExplicitStageDiagnostic()
    {
        const string source = "float vertexEntry() { return AA.Fill(0.0); }\nfloat fragmentEntry() { return AA.Fill(0.0); }";
        var diagnostic = Assert.Single(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "vertexEntry", HlsxShaderStageMask.Vertex));
        Assert.Empty(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "fragmentEntry", HlsxShaderStageMask.Pixel));

        var exception = Assert.Throws<InvalidOperationException>(() => HlsxStandardLibraryTransform.RewriteGraphicsPipeline(source, "vertexEntry", "fragmentEntry"));
        Assert.Equal(diagnostic.ToString(), exception.Message);
    }

    [Fact]
    public void StandardLibraryRewritePreservesNonCodeAndExplicitEntrySelection()
    {
        const string source = "// Math.Pi and AA.Fill(0.0)\nfloat selected() { return Math.Pi; }\nfloat unused() { return AA.Fill(0.0); }";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source, "selected", HlsxShaderStageMask.Vertex);

        Assert.Contains("// Math.Pi and AA.Fill(0.0)", rewritten, StringComparison.Ordinal);
        Assert.Contains("float selected() { return _Math_Pi; }", rewritten, StringComparison.Ordinal);
        Assert.Contains("float unused() { return _AA_Fill(0.0); }", rewritten, StringComparison.Ordinal);
    }
}
