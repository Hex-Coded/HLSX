using System.Linq;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Language.Tests.ShaderLanguage;

public sealed class HlsxSourceSnapshotTests
{
    [Fact]
    public void Snapshot_ProvidesConsistentSegmentsMasksAndStructuralQueries()
    {
        const string source = """
float topLevel = 1.0;
// hidden comment
float4 textProbe = "{ not code }";
#define HIDDEN_VALUE 3
float4 main(float2 uv)
{
    float nested = topLevel;
    return float4(uv, nested, 1.0);
}
""";
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);

        Assert.Equal(source, snapshot.Source);
        Assert.Equal(source.Length, snapshot.CodeMask.Length);
        Assert.Equal(source.Length, snapshot.CommentMask.Length);
        Assert.Same(snapshot.CodeMask, snapshot.CodeMask);
        Assert.Same(snapshot.CommentMask, snapshot.CommentMask);

        int topLevel = source.IndexOf("float topLevel", StringComparison.Ordinal);
        int comment = source.IndexOf("hidden comment", StringComparison.Ordinal);
        int literal = source.IndexOf("{ not code }", StringComparison.Ordinal);
        int preprocessor = source.IndexOf("#define", StringComparison.Ordinal);
        int nested = source.IndexOf("float nested", StringComparison.Ordinal);
        int openBrace = source.IndexOf('{', source.IndexOf("main", StringComparison.Ordinal));
        int closeBrace = source.LastIndexOf('}');

        Assert.True(snapshot.IsCodePosition(topLevel));
        Assert.False(snapshot.IsCodePosition(comment));
        Assert.False(snapshot.IsCodePosition(literal));
        Assert.False(snapshot.IsCodePosition(preprocessor));
        Assert.True(snapshot.IsExecutableRange(topLevel, "float".Length));
        Assert.False(snapshot.IsExecutableRange(comment, "hidden".Length));
        Assert.False(snapshot.IsExecutableRange(literal, "not code".Length));
        Assert.True(snapshot.IsTopLevelPosition(topLevel));
        Assert.False(snapshot.IsTopLevelPosition(nested));
        Assert.Equal(closeBrace, snapshot.FindMatchingBrace(openBrace));

        Assert.DoesNotContain("hidden comment", snapshot.CodeMask, StringComparison.Ordinal);
        Assert.DoesNotContain("{ not code }", snapshot.CodeMask, StringComparison.Ordinal);
        Assert.DoesNotContain("#define HIDDEN_VALUE 3", snapshot.CodeMask, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden comment", snapshot.CommentMask, StringComparison.Ordinal);
        Assert.Contains("\"{ not code }\"", snapshot.CommentMask, StringComparison.Ordinal);
        Assert.Contains("#define HIDDEN_VALUE 3", snapshot.CommentMask, StringComparison.Ordinal);
    }


    [Fact]
    public void FindFirstLineCommentIndex_UsesTheExistingSnapshotRange()
    {
        const string source = "float a = 1; // first\nfloat b = 2; // second\n";
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        int secondLineStart = source.IndexOf("float b", StringComparison.Ordinal);
        int secondLineLength = source.IndexOf('\n', secondLineStart) - secondLineStart;
        int expected = source.IndexOf("// second", StringComparison.Ordinal);

        Assert.Equal(expected, snapshot.FindFirstLineCommentIndex(secondLineStart, secondLineLength));
        Assert.Equal(-1, snapshot.FindFirstLineCommentIndex(0, "float a = 1;".Length));
    }


    [Fact]
    public void Snapshot_OwnsTrailingCommentsAndCodeNavigation()
    {
        const string source = "float a = 1; // first\nfloat4 main()\n{\n    return 1;\n}\n";
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        int declarationEnd = source.IndexOf(';') + 1;
        int main = source.IndexOf("main", StringComparison.Ordinal);
        int openBrace = source.IndexOf('{', main);
        int closeBrace = source.IndexOf('}', openBrace);

        Assert.True(snapshot.TryGetTrailingLineComment(declarationEnd, out string comment, out int commentStart));
        Assert.Equal("// first", comment);
        Assert.Equal(source.IndexOf("// first", StringComparison.Ordinal), commentStart);
        Assert.Equal(openBrace, snapshot.FindNextNonWhitespace(source.IndexOf('\n', main) + 1));
        Assert.Equal(closeBrace, snapshot.FindMatchingBrace(openBrace));
        Assert.True(snapshot.IsTopLevelPosition(main));
        Assert.False(snapshot.IsTopLevelPosition(source.IndexOf("return", StringComparison.Ordinal)));
    }

    [Fact]
    public void RemoveComments_PreservesNonCommentTextAndLineStructure()
    {
        const string source = "float a = 1; // remove me\nfloat4 textProbe = \"// keep me\";\n/* block\ncomment */\nfloat b = 2;";
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);

        string result = snapshot.RemoveComments();

        Assert.DoesNotContain("remove me", result, StringComparison.Ordinal);
        Assert.DoesNotContain("block", result, StringComparison.Ordinal);
        Assert.Contains("\"// keep me\"", result, StringComparison.Ordinal);
        Assert.Contains("float a = 1;", result, StringComparison.Ordinal);
        Assert.Contains("float b = 2;", result, StringComparison.Ordinal);
        Assert.Equal(source.Count(static character => character == '\n'), result.Count(static character => character == '\n'));
    }
}
