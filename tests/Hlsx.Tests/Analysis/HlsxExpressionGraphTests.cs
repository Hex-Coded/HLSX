using Hlsx.Language.Analysis;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxExpressionGraphTests
{
    [Fact]
    public void Build_RespectsArithmeticPrecedenceAndExactReferences()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float depth = 1.0;
    float depthAudioReactivity = 20.0;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = depth * (1.0 + Audio.Bass * depthAudioReactivity);
    return value.xxxx;
}
""";
        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        Assert.True(index.TryGetParameter("depthAudioReactivity", out HlsxParameterReference parameter));
        HlsxParameterUsage usage = Assert.Single(parameter.Usages);

        HlsxExpressionGraph graph = HlsxExpressionGraphBuilder.Build(source, usage.ExpressionSpan, usage.ParameterSpan, index);

        Assert.True(graph.IsComplete);
        Assert.Equal(HlsxExpressionNodeKind.Binary, graph.Root.Kind);
        Assert.Equal("*", graph.Root.Operator);
        Assert.Equal("float", graph.Root.HlslType);
        Assert.Equal("depth", graph.Root.Children[0].SymbolName);

        HlsxExpressionNode group = graph.Root.Children[1];
        Assert.Equal(HlsxExpressionNodeKind.Group, group.Kind);
        HlsxExpressionNode add = Assert.Single(group.Children);
        Assert.Equal("+", add.Operator);

        HlsxExpressionNode multiply = add.Children[1];
        Assert.Equal("*", multiply.Operator);
        Assert.Equal(HlsxExpressionReferenceKind.EngineValue, multiply.Children[0].ReferenceKind);
        Assert.Equal("Audio.Bass", multiply.Children[0].SymbolName);
        Assert.Equal(HlsxExpressionReferenceKind.MaterialParameter, multiply.Children[1].ReferenceKind);
        Assert.Equal("depthAudioReactivity", multiply.Children[1].SymbolName);
        Assert.Equal("Audio.Bass", source.Substring(multiply.Children[0].Span.Start, multiply.Children[0].Span.Length));
    }

    [Fact]
    public void Build_RecognizesEngineVectorSwizzleAsScalarMember()
    {
        const string source = "float value = Mouse.HostUV.x * Audio.Bass;";
        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        HlsxEngineValueUsage bass = Assert.Single(index.GetEngineValueUsages("Audio.Bass"));

        HlsxExpressionGraph graph = HlsxExpressionGraphBuilder.Build(source, bass.ExpressionSpan, bass.Span, index);

        Assert.True(graph.IsComplete);
        Assert.Equal(HlsxExpressionNodeKind.Binary, graph.Root.Kind);
        HlsxExpressionNode member = graph.Root.Children[0];
        Assert.Equal(HlsxExpressionNodeKind.MemberAccess, member.Kind);
        Assert.Equal("x", member.SymbolName);
        Assert.Equal("float", member.HlslType);
        HlsxExpressionNode hostUv = Assert.Single(member.Children);
        Assert.Equal(HlsxExpressionReferenceKind.EngineValue, hostUv.ReferenceKind);
        Assert.Equal("Mouse.HostUV", hostUv.SymbolName);
        Assert.Equal("float2", hostUv.HlslType);
    }

    [Fact]
    public void Build_RecognizesExplicitNumericCastAsTypedCall()
    {
        const string source = "uint value = uint(Audio.Bass);";
        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        HlsxEngineValueUsage bass = Assert.Single(index.GetEngineValueUsages("Audio.Bass"));

        HlsxExpressionGraph graph = HlsxExpressionGraphBuilder.Build(source, bass.ExpressionSpan, bass.Span, index);

        Assert.True(graph.IsComplete);
        Assert.Equal(HlsxExpressionNodeKind.Call, graph.Root.Kind);
        Assert.Equal("uint", graph.Root.SymbolName);
        Assert.Equal("uint", graph.Root.HlslType);
        HlsxExpressionNode argument = Assert.Single(graph.Root.Children);
        Assert.Equal("Audio.Bass", argument.SymbolName);
        Assert.Equal("float", argument.HlslType);
    }

    [Fact]
    public void Build_ParsesFunctionArgumentsWithoutTreatingCalleeAsDependency()
    {
        const string source = "float2 result = Math.Rotate(Mouse.HostUV, rotation);";
        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        HlsxEngineValueUsage hostUv = Assert.Single(index.GetEngineValueUsages("Mouse.HostUV"));

        int expressionStart = source.IndexOf("Math.Rotate", StringComparison.Ordinal);
        int expressionLength = source.IndexOf(';', expressionStart) - expressionStart;
        HlsxExpressionGraph graph = HlsxExpressionGraphBuilder.Build(source, new HlsxSourceSpan(expressionStart, expressionLength), hostUv.Span, index);

        Assert.True(graph.IsComplete);
        Assert.Equal(HlsxExpressionNodeKind.Call, graph.Root.Kind);
        Assert.Equal("Math.Rotate", graph.Root.SymbolName);
        Assert.Equal(2, graph.Root.Children.Count);
        Assert.Equal("Mouse.HostUV", graph.Root.Children[0].SymbolName);
        Assert.Equal("rotation", graph.Root.Children[1].SymbolName);
    }

    [Fact]
    public void Build_TracksExactBinaryAndUnaryOperatorSpans()
    {
        const string source = "float value = -Audio.Bass + 2.0;";
        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        HlsxEngineValueUsage bass = Assert.Single(index.GetEngineValueUsages("Audio.Bass"));

        HlsxExpressionGraph graph = HlsxExpressionGraphBuilder.Build(source, bass.ExpressionSpan, bass.Span, index);

        Assert.True(graph.IsComplete);
        Assert.Equal(HlsxExpressionNodeKind.Binary, graph.Root.Kind);
        Assert.Equal("+", graph.Root.Operator);
        Assert.Equal("+", source.Substring(graph.Root.OperatorSpan.Start, graph.Root.OperatorSpan.Length));
        HlsxExpressionNode unary = graph.Root.Children[0];
        Assert.Equal(HlsxExpressionNodeKind.Unary, unary.Kind);
        Assert.Equal("-", unary.Operator);
        Assert.Equal("-", source.Substring(unary.OperatorSpan.Start, unary.OperatorSpan.Length));
    }

    [Fact]
    public void Build_NormalizesCompoundAssignmentToRightHandExpression()
    {
        const string source = "uv += Time * float2(0.5, 1.0);";
        HlsxSourceReferenceIndex index = HlsxSourceReferenceIndex.Build(source);
        HlsxEngineValueUsage time = Assert.Single(index.GetEngineValueUsages("Time"));

        HlsxExpressionGraph graph = HlsxExpressionGraphBuilder.Build(source, time.ExpressionSpan, time.Span, index);

        Assert.True(graph.IsComplete);
        Assert.Equal(HlsxExpressionNodeKind.Binary, graph.Root.Kind);
        Assert.Equal("*", graph.Root.Operator);
        Assert.Equal("Time", graph.Root.Children[0].SymbolName);
        Assert.Equal("float2", graph.Root.Children[1].HlslType);
        Assert.Equal("Time * float2(0.5, 1.0)", source.Substring(graph.ExpressionSpan.Start, graph.ExpressionSpan.Length));
    }
}
