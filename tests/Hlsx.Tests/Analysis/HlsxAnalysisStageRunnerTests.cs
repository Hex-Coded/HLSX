using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxAnalysisStageRunnerTests
{
    [Fact]
    public void Run_ReturnsStageResultWithoutAddingDiagnostic()
    {
        List<HlsxDiagnostic> diagnostics = [];

        int result = HlsxAnalysisStageRunner.Run(
            "source",
            diagnostics,
            HlsxDiagnosticCodes.SourceUsageAnalysisFailed,
            "Source usage analysis failed",
            -1,
            () => 42);

        Assert.Equal(42, result);
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void Run_RecoverableFailureReturnsFallbackAndAddsError()
    {
        List<HlsxDiagnostic> diagnostics = [];

        int result = HlsxAnalysisStageRunner.Run(
            "float4 main() : SV_TARGET { return 0; }",
            diagnostics,
            HlsxDiagnosticCodes.PassGraphParsingFailed,
            "Pass graph parsing failed",
            17,
            () => throw new InvalidOperationException("broken parser"));

        HlsxDiagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(17, result);
        Assert.Equal(HlsxDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(HlsxDiagnosticCodes.PassGraphParsingFailed, diagnostic.Code);
        Assert.Equal("Pass graph parsing failed: broken parser", diagnostic.Message);
    }

    [Fact]
    public void Run_ActionFailureAddsErrorAndAllowsAnalysisToContinue()
    {
        List<HlsxDiagnostic> diagnostics = [];
        bool continued = false;

        HlsxAnalysisStageRunner.Run(
            "source",
            diagnostics,
            HlsxDiagnosticCodes.AnnotationValidationFailed,
            "Annotation validation failed",
            () => throw new FormatException("bad annotation state"));
        continued = true;

        HlsxDiagnostic diagnostic = Assert.Single(diagnostics);
        Assert.True(continued);
        Assert.Equal(HlsxDiagnosticCodes.AnnotationValidationFailed, diagnostic.Code);
        Assert.Equal("Annotation validation failed: bad annotation state", diagnostic.Message);
    }

    [Fact]
    public void Run_DoesNotContainOutOfMemoryFailure()
    {
        List<HlsxDiagnostic> diagnostics = [];

        Assert.Throws<OutOfMemoryException>(() => HlsxAnalysisStageRunner.Run(
            "source",
            diagnostics,
            HlsxDiagnosticCodes.SourceUsageAnalysisFailed,
            "Source usage analysis failed",
            0,
            () => throw new OutOfMemoryException("fatal")));

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void Run_DoesNotContainAccessViolationFailure()
    {
        List<HlsxDiagnostic> diagnostics = [];

        Assert.Throws<AccessViolationException>(() => HlsxAnalysisStageRunner.Run(
            "source",
            diagnostics,
            HlsxDiagnosticCodes.SourceUsageAnalysisFailed,
            "Source usage analysis failed",
            0,
            () => throw new AccessViolationException("fatal")));

        Assert.Empty(diagnostics);
    }
}
