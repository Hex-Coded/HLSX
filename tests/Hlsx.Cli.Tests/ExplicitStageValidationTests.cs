using System.Text.Json;
using Hlsx.Compiler;
using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class ExplicitStageValidationTests
{
    const string VertexSource = "float ResolveMask(float distance) { return AA.Fill(distance); } float4 main(float4 position : POSITION) : SV_POSITION { return position * ResolveMask(position.x); }";
    const string ComputeSource = "RWStructuredBuffer<float> values : register(u0); float ResolveMask(float distance) { return AA.Fill(distance); } [numthreads(1, 1, 1)] void computeMain(uint3 id : SV_DispatchThreadID) { values[id.x] = ResolveMask(float(id.x)); }";

    [Theory]
    [InlineData(ShaderStage.Vertex, "main", VertexSource)]
    [InlineData(ShaderStage.Compute, "computeMain", ComputeSource)]
    public void SelectedStageRejectsReachableDerivativeOverloadBeforeNativeCompilation(ShaderStage stage, string entryPoint, string source)
    {
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
        foreach(HlsxCompilationResult result in new[] { HlsxCompiler.Compile(source, ShaderTarget.Spirv, entryPoint, stage), HlsxCompiler.Compile(document, ShaderTarget.Spirv, entryPoint, stage) })
        {
            Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
            Assert.Null(result.Code);
            Assert.Null(result.NativeDiagnostics);
            HlsxCompilerDiagnostic diagnostic = Assert.Single(result.Diagnostics.Where(diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable));
            Assert.Equal(HlsxCompilerDiagnosticOrigin.Language, diagnostic.Origin);
            Assert.Equal("AA.Fill", diagnostic.TargetName);
            Assert.Contains(stage.ToString(), diagnostic.Message, StringComparison.Ordinal);
            Assert.Contains("Derivatives", diagnostic.Message, StringComparison.Ordinal);
        }
        using CliTestWorkspace workspace = new();
        string input = workspace.WriteShader(source);
        using JsonDocument report = CliTestWorkspace.RunJson(1, "compile", input, "--target", "spirv", "--stage", stage.ToString().ToLowerInvariant(), "--entry", entryPoint);
        Assert.Contains(report.RootElement.GetProperty("diagnostics").EnumerateArray(), diagnostic => diagnostic.GetProperty("code").GetString() == HlsxDiagnosticCodes.StandardLibraryStageUnavailable && diagnostic.GetProperty("origin").GetString() == "HLSX");
        Assert.Single(Directory.GetFiles(workspace.Root));
    }

    [NativeSlangFact]
    public void ExplicitSoftnessCompilesInComputeAndVertexStages()
    {
        foreach((string source, string entryPoint, ShaderStage stage) in new[] { (VertexSource, "main", ShaderStage.Vertex), (ComputeSource, "computeMain", ShaderStage.Compute) })
        {
            HlsxCompilationResult result = HlsxCompiler.Compile(source.Replace("AA.Fill(distance)", "AA.Fill(distance, 0.1)", StringComparison.Ordinal), ShaderTarget.Spirv, entryPoint, stage);
            Assert.True(result.Succeeded, $"{string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
            Assert.NotEmpty(result.Code!);
        }
    }

    [NativeSlangFact]
    public void UnselectedPixelRootDoesNotPreventComputeCompilation()
    {
        const string source = "float4 main(float4 position : SV_POSITION) : SV_TARGET { return float4(AA.Fill(position.x), 0, 0, 1); } RWStructuredBuffer<uint> values : register(u0); [numthreads(1, 1, 1)] void computeMain(uint3 id : SV_DispatchThreadID) { values[id.x] = 1; }";
        HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.Spirv, "computeMain", ShaderStage.Compute);
        Assert.True(result.Succeeded, $"{string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
        Assert.NotEmpty(result.Code!);
    }
}
