using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Language.Tests.ShaderLanguage;

public sealed class HlsxTextStructureTests
{
    [Fact]
    public void MatchingNavigation_HandlesNestedBalancedDelimiters()
    {
        const string text = "Root<float2, Pair<int, float>>(value)";
        int genericOpen = text.IndexOf('<');
        int genericClose = HlsxTextStructure.FindMatchingForward(text, genericOpen, '<', '>');
        Assert.Equal(text.LastIndexOf('>'), genericClose);
        Assert.Equal(genericOpen, HlsxTextStructure.FindMatchingBackward(text, genericClose, '<', '>'));
    }

    [Fact]
    public void MatchingNavigation_RespectsForwardLimit()
    {
        const string text = "(one(two)) tail";
        int open = text.IndexOf('(');
        int close = text.LastIndexOf(')');
        Assert.Equal(close, HlsxTextStructure.FindMatchingForward(text, open, text.Length, '(', ')'));
        Assert.Equal(-1, HlsxTextStructure.FindMatchingForward(text, open, close, '(', ')'));
    }

    [Fact]
    public void TopLevelNavigation_IgnoresNestedGenericParenAndBracketContent()
    {
        const string text = "float4, Map<float2, Pair<int, float>>, Func(a, b), values[1, 2]";
        IReadOnlyList<string> parts = HlsxTextStructure.SplitTopLevel(text, ',');
        Assert.Equal(4, parts.Count);
        Assert.Equal("float4", parts[0].Trim());
        Assert.Equal("Map<float2, Pair<int, float>>", parts[1].Trim());
        Assert.Equal("Func(a, b)", parts[2].Trim());
        Assert.Equal("values[1, 2]", parts[3].Trim());
        Assert.Equal(6, HlsxTextStructure.FindTopLevel("float4=value<float, int>", '='));
        Assert.Equal(-1, HlsxTextStructure.FindTopLevel("Func(a = b)", '='));
    }

    [Theory]
    [InlineData('_', true, true)]
    [InlineData('A', true, true)]
    [InlineData('z', true, true)]
    [InlineData('7', false, true)]
    [InlineData('-', false, false)]
    public void IdentifierSyntax_FreezesSharedStartAndPartRules(char value, bool isStart, bool isPart)
    {
        Assert.Equal(isStart, HlsxIdentifierSyntax.IsStart(value));
        Assert.Equal(isPart, HlsxIdentifierSyntax.IsPart(value));
    }
}
