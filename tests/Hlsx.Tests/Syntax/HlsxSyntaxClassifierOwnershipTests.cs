using Hlsx.Language.Syntax;
using SyntaxTools;
using Xunit;

namespace Hlsx.Tests.Syntax;

public sealed class HlsxSyntaxClassifierOwnershipTests
{
    [Fact]
    public async Task HlsxDocument_PreservesHlslSlangAndHlsxOwnershipInOneSnapshot()
    {
        const string source = """
typealias Scalar = float;

struct ValueBox<T>
{
    T Value;
}

extension<T> ValueBox<T> where T : IScale
{
}

float amount = 0.5; // [Range(0, 1)] [Group(Main)]

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / max(Size, float2(1.0, 1.0));
    float odd = Math.IsOdd(floor(uv.x * 8.0));
    float t = Time;
    return float4(odd, t, uv.y, 1.0);
}
""";

        HlsxSyntaxClassifier classifier = new();
        SyntaxSnapshot snapshot = await classifier.ClassifyAsync(new SyntaxClassificationRequest(source, 7));
        IReadOnlyList<SyntaxSpan> spans = SyntaxSpanFlattener.Flatten(snapshot.Spans, source.Length);

        AssertScope(source, spans, "typealias", "keyword.declaration.slang");
        AssertScope(source, spans, "extension", "keyword.declaration.slang");
        AssertScope(source, spans, "where", "keyword.declaration.slang");
        AssertScope(source, spans, "float", "type.builtin.hlsl");
        AssertScope(source, spans, "SV_POSITION", "semantic.hlsl");
        AssertScope(source, spans, "Math", "namespace.builtin.hlsx");
        AssertScope(source, spans, "IsOdd", "function.builtin.hlsx");
        AssertScope(source, spans, "Size", "variable.builtin.draw.hlsx");
        AssertScope(source, spans, "Time", "variable.builtin.hlsx");
        AssertScope(source, spans, "Range", "attribute.tag.hlsx");
        AssertScope(source, spans, "Group", "attribute.tag.hlsx");
    }

    [Fact]
    public async Task HlslControlFlowAttribute_RemainsHlslRatherThanHlsxMetadata()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float sum = 0.0;
    [unroll]
    for(int i = 0; i < 4; i++)
        sum += float(i);
    return float4(sum, 0.0, 0.0, 1.0);
}
""";

        HlsxSyntaxClassifier classifier = new();
        SyntaxSnapshot snapshot = await classifier.ClassifyAsync(new SyntaxClassificationRequest(source, 8));
        IReadOnlyList<SyntaxSpan> spans = SyntaxSpanFlattener.Flatten(snapshot.Spans, source.Length);

        AssertScope(source, spans, "unroll", "attribute.tag.hlsl");
        AssertScope(source, spans, "for", "keyword.control.hlsl");
    }

    [Fact]
    public async Task SlangDoubleBracketAttribute_IsLanguageQualifiedAsSlang()
    {
        const string source = """
[[ForceUnroll]]
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return 1.0;
}
""";

        HlsxSyntaxClassifier classifier = new();
        SyntaxSnapshot snapshot = await classifier.ClassifyAsync(new SyntaxClassificationRequest(source, 9));
        IReadOnlyList<SyntaxSpan> spans = SyntaxSpanFlattener.Flatten(snapshot.Spans, source.Length);

        AssertScope(source, spans, "ForceUnroll", "attribute.tag.slang");
    }

    [Fact]
    public async Task SlangCompatibilitySyntax_ClassifiesNamespacePropertyOptionalAndSubscriptConstructs()
    {
        const string source = """
namespace User.Tools
{
    struct Sample
    {
        property Optional<float> Value
        {
            get { return none; }
            set { }
        }

        __subscript(int index) -> float
        {
            get { return 0.0; }
        }
    }
}
""";

        HlsxSyntaxClassifier classifier = new();
        SyntaxSnapshot snapshot = await classifier.ClassifyAsync(new SyntaxClassificationRequest(source, 10));
        IReadOnlyList<SyntaxSpan> spans = SyntaxSpanFlattener.Flatten(snapshot.Spans, source.Length);

        AssertScope(source, spans, "namespace", "keyword.declaration.slang");
        AssertScope(source, spans, "property", "keyword.declaration.slang");
        AssertScope(source, spans, "Optional", "type.builtin.slang");
        AssertScope(source, spans, "get", "keyword.declaration.slang");
        AssertScope(source, spans, "set", "keyword.declaration.slang");
        AssertScope(source, spans, "none", "constant.language.slang");
        AssertScope(source, spans, "__subscript", "keyword.declaration.slang");
    }

    [Fact]
    public async Task SpacedDottedPathsAndBarePathsRetainHlsxScopes()
    {
        const string source = "float value = Metrics . Cpu . Usage + Rand.Global + Time;";
        HlsxSyntaxClassifier classifier = new();
        SyntaxSnapshot snapshot = await classifier.ClassifyAsync(new SyntaxClassificationRequest(source, 11));
        IReadOnlyList<SyntaxSpan> spans = SyntaxSpanFlattener.Flatten(snapshot.Spans, source.Length);
        AssertScope(source, spans, "Usage", "variable.builtin.metrics.hlsx");
        AssertScope(source, spans, "Global", "variable.builtin.hlsx");
        AssertScope(source, spans, "Time", "variable.builtin.hlsx");
    }

    [Fact]
    public async Task NumericTokensPreserveCodeAndAnnotationBoundaries()
    {
        const string source = "float amount = 12e-3+45; // [Range(-67e+2, 89)]";
        HlsxSyntaxClassifier classifier = new();
        SyntaxSnapshot snapshot = await classifier.ClassifyAsync(new SyntaxClassificationRequest(source, 12));
        IReadOnlyList<SyntaxSpan> spans = SyntaxSpanFlattener.Flatten(snapshot.Spans, source.Length);
        AssertScope(source, spans, "12e-3", "constant.numeric.hlsl");
        AssertScope(source, spans, "45", "constant.numeric.hlsl");
        AssertScope(source, spans, "-67e+2", "attribute.number.hlsx");
        AssertScope(source, spans, "89", "attribute.number.hlsx");
    }

    static void AssertScope(string source, IReadOnlyList<SyntaxSpan> spans, string token, string expectedScope)
    {
        int index = source.IndexOf(token, StringComparison.Ordinal);
        Assert.True(index >= 0, $"Token '{token}' was not found in the test source.");
        SyntaxSpan span = Assert.Single(spans.Where(candidate => candidate.Start <= index && candidate.EndExclusive >= index + token.Length));
        Assert.Equal(expectedScope, span.Scope.Value);
    }
}
