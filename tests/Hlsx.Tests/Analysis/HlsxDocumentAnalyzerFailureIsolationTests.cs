using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxDocumentAnalyzerFailureIsolationTests
{
    [Fact]
    public void Analyze_ReflectorFailureStillCompletesIndependentSourceAnalysis()
    {
        string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(Time.xxx, 1.0);
}
""";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(
            source,
            _ => throw new InvalidOperationException("reflection failed"));

        Assert.Contains(document.Diagnostics, diagnostic =>
            diagnostic.Code == HlsxDiagnosticCodes.ParameterReflectionFailed &&
            diagnostic.Message == "Parameter reflection failed: reflection failed");
        Assert.True(document.Features.UsesTime);
    }

    [Fact]
    public void Analyze_ReflectorOutOfMemoryFailureRemainsFatal()
    {
        Assert.Throws<OutOfMemoryException>(() => HlsxDocumentAnalyzer.Analyze(
            "float4 main() : SV_TARGET { return 0; }",
            _ => throw new OutOfMemoryException("fatal")));
    }
}
