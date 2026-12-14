using Hlsx.Language.Analysis;
using Hlsx.Language.Compilation;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Tests;

public class HlsxSourceTextTests
{
    [Fact]
    public void SplitCodeAndComment_KeepsCommentPrefix_AndRoundTripsTheLine()
    {
        const string line = "float speed = 1.0; // [Range(0,10)]";
        HlsxSourceText.SplitCodeAndComment(line, out string code, out string comment);
        Assert.Equal("float speed = 1.0; ", code);
        Assert.Equal("// [Range(0,10)]", comment);
        Assert.Equal(line, code + comment);
    }

    [Fact]
    public void SplitCodeAndCommentText_StripsSlashesAndTrims()
    {
        HlsxSourceText.SplitCodeAndCommentText("float x; //   [Hide]  ", out string code, out string text);
        Assert.Equal("float x; ", code);
        Assert.Equal("[Hide]", text);
    }

    [Fact]
    public void Split_WithoutComment_ReturnsWholeLineAsCode()
    {
        HlsxSourceText.SplitCodeAndComment("float x;", out string code, out string comment);
        Assert.Equal("float x;", code);
        Assert.Equal("", comment);
        Assert.Equal(-1, HlsxSourceText.FindLineCommentIndex("float x;"));
    }
}

public class HlsxNameFormattingTests
{
    [Fact]
    public void MakeFriendlyName_SplitsCamelCase_AndCapitalizes()
    {
        Assert.Equal("Cool Tex", HlsxNameFormatting.MakeFriendlyName("coolTex"));
        Assert.Equal("Audio tex", HlsxNameFormatting.MakeFriendlyName("audio_tex"));
    }

    [Fact]
    public void MakeFriendlyName_UsesFallback_ForEmptyOrUndisplayableNames()
    {
        Assert.Equal("Resource", HlsxNameFormatting.MakeFriendlyName(""));
        Assert.Equal("Resource", HlsxNameFormatting.MakeFriendlyName("___"));
        Assert.Equal("Parameter", HlsxNameFormatting.MakeFriendlyName(null, "Parameter"));
    }
}

public class HlsxParseCacheTests
{
    [Fact]
    public void GetOrParse_ParsesOncePerDistinctSource_AndAgainAfterEvict()
    {
        int parses = 0;
        HlsxParseCache<string> cache = new(static value => value);

        string Parse(string s)
        {
            parses++;
            return s.ToUpperInvariant();
        }

        Assert.Equal("ABC", cache.GetOrParse("abc", Parse));
        Assert.Equal("ABC", cache.GetOrParse("abc", Parse));
        Assert.Equal(1, parses);

        Assert.Equal("XYZ", cache.GetOrParse("xyz", Parse));
        Assert.Equal(2, parses);

        cache.Evict();

        Assert.Equal("ABC", cache.GetOrParse("abc", Parse));
        Assert.Equal(3, parses);
    }
}

public class HlsxSourceDeclarationFinderTests
{
    [Fact]
    public void FindNameIndex_SkipsMemberAccesses_LikeTheUsageScanner()
    {
        // 'state.time' must not count; the standalone 'time' later must.
        const string source = "float a = state.time; float b = time;";
        int index = HlsxSourceDeclarationFinder.FindNameIndex(source, "time");
        Assert.Equal(source.IndexOf("= time") + 2, index);
    }

    [Fact]
    public void FindNameIndex_ReturnsMinusOne_WhenOnlyMemberAccessesExist()
    {
        Assert.Equal(-1, HlsxSourceDeclarationFinder.FindNameIndex("float a = state.time;", "time"));
        // Whitespace around the dot is still a member access.
        Assert.Equal(-1, HlsxSourceDeclarationFinder.FindNameIndex("float a = state . time;", "time"));
    }

    [Fact]
    public void FindNameIndex_StillFindsPlainReferencesAndDeclarations()
    {
        const string source = "cbuffer P : register(b0) { float time; }";
        Assert.Equal(source.IndexOf("time;"), HlsxSourceDeclarationFinder.FindNameIndex(source, "time"));
    }
}