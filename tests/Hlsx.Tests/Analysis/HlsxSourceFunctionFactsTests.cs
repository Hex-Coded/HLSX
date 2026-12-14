using Hlsx.Language.Analysis;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxSourceFunctionFactsTests
{
    [Theory]
    [InlineData("const in float3 value : POSITION", "float3", "value")]
    [InlineData("inout float4 value", "float4", "value")]
    [InlineData("inlineType value", "inlineType", "value")]
    [InlineData("const\tfloat value", "const\tfloat", "value")]
    [InlineData("vector<float, 3> value = 0", "vector<float, 3>", "value")]
    public void ParameterReadingPreservesModifierBoundaries(string text, string type, string name)
    {
        Assert.True(HlsxSourceFunctionFacts.TryReadParameter(text, out HlsxSourceFunctionParameter parameter));
        Assert.Equal(type, parameter.Type);
        Assert.Equal(name, parameter.Name);
    }

    [Theory]
    [InlineData("float3", "float3")]
    [InlineData(" vector < float , 3 > ", "vector<float,3>")]
    [InlineData("\t\r\n\u2003", "")]
    [InlineData("", "")]
    public void TypeNormalizationRemovesWhitespaceWithoutChangingCase(string source, string expected)
    {
        Assert.Equal(expected, HlsxSourceFunctionFacts.NormalizeTypeText(source));
    }

    [Fact]
    public void NamespaceDiscoveryMatchesOnlyExactKeyword()
    {
        const string code = "namespace Outer { namespace Inner { } } namespaceExtra Wrong { } Namespace WrongCase { }";
        IReadOnlyList<HlsxSourceNamespaceScope> scopes = HlsxSourceNamespaceFacts.FindScopes(code);
        Assert.Equal(new[] { "Outer", "Outer.Inner" }, scopes.Select(scope => scope.QualifiedName));
    }
}
