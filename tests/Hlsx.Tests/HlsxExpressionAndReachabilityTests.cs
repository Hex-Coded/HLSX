using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxExpressionAndReachabilityTests
{
    [Theory]
    [InlineData("float", "float")]
    [InlineData(" FLOAT4 ", "float4")]
    [InlineData("half2x4", "half2x4")]
    [InlineData("bool3x2", "bool3x2")]
    [InlineData("double4x4", "double4x4")]
    [InlineData("float1x4", "")]
    [InlineData("float4x5", "")]
    [InlineData("float4x4Extra", "")]
    [InlineData("CustomType", "")]
    [InlineData("length", "float")]
    [InlineData("all", "bool")]
    public void ExpressionCallInferencePreservesRecognizedTypes(string callee, string expected)
    {
        Assert.Equal(expected, HlsxExpressionTypeFacts.InferCallType(callee, []));
    }

    [Theory]
    [InlineData("+", "float3", "int", "float3")]
    [InlineData("*", "half2", "double", "double2")]
    [InlineData("+", "float2", "float3", "")]
    [InlineData("+", "int", "uint", "")]
    [InlineData("==", "float2", "float2", "bool")]
    public void ExpressionNumericPromotionPreservesExistingPolicy(string operation, string left, string right, string expected)
    {
        Assert.Equal(expected, HlsxExpressionTypeFacts.InferBinaryType(operation, left, right));
    }

    [Fact]
    public void ExactOverloadResolutionAndConservativeDependenciesRemainDistinct()
    {
        const string source = "float Choose(float value) { return AA.Fill(value); }\nfloat Choose(int value) { return value; }\nfloat exactEntry() { return Choose(1); }\nfloat uncertainEntry() { return Choose(unknownValue); }";
        var snapshot = HlsxSourceScanner.CreateSnapshot(source);
        var exact = HlsxStandardLibraryStageReachability.Analyze(snapshot, "exactEntry", HlsxShaderStageMask.Vertex);
        var exactCallee = Assert.Single(exact.Single(function => function.Name == "exactEntry").Callees);
        Assert.Equal("int", Assert.Single(exactCallee.Parameters).Type);
        Assert.Equal(HlsxShaderStageMask.Vertex, exactCallee.Stages);
        Assert.Empty(exact.Single(function => function.Name == "uncertainEntry").Callees);

        var dependencies = HlsxStandardLibraryStageReachability.BuildDependencyGraph(snapshot);
        Assert.Equal(new[] { "float", "int" }, dependencies.Single(function => function.Name == "uncertainEntry").Callees.Select(function => Assert.Single(function.Parameters).Type));
        Assert.Empty(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "exactEntry", HlsxShaderStageMask.Vertex));
    }

    [Fact]
    public void StageDiagnosticsPreserveSourceOrderAcrossReachableAndUnreachableFunctions()
    {
        const string source = "float first(float value) { return AA.Fill(value); }\nfloat unused(float value) { return AA.Fill(value); }\nfloat second(float value) { return AA.Stroke(value, 0.5); }\nfloat entry() { return first(0.0) + second(0.0) + AA.Fill(0.0, 0.1); }";
        var diagnostics = HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "entry", HlsxShaderStageMask.Vertex);
        Assert.Equal(new[] { "AA.Fill", "AA.Stroke" }, diagnostics.Select(diagnostic => diagnostic.TargetName));
        Assert.Equal(new[] { source.IndexOf("AA.Fill", StringComparison.Ordinal), source.IndexOf("AA.Stroke", StringComparison.Ordinal) }, diagnostics.Select(diagnostic => diagnostic.StartIndex));
        Assert.All(diagnostics, diagnostic => Assert.Equal(HlsxDiagnosticCodes.StandardLibraryStageUnavailable, diagnostic.Code));
        Assert.Contains("Use 'float AA.Fill(float distance, float softness)'", diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Empty(HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "entry", HlsxShaderStageMask.Pixel));
        var computeDiagnostics = HlsxStandardLibraryTransform.ValidateEntryPointStage(source, "entry", HlsxShaderStageMask.Compute);
        Assert.Equal("AA.Fill", computeDiagnostics[0].TargetName);
        Assert.Equal("AA.Stroke", computeDiagnostics[1].TargetName);
    }
}
