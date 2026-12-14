using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Language.Tests;

public sealed class HlsxAnnotationDiagnosticTests
{
    [Fact]
    public void Analyze_ReportsInvalidRangeAnnotation()
    {
        string hlsl = """
cbuffer Params : register(b0)
{
    float x = 0.5; // [Range(foo, 1)]
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.InvalidRangeAnnotation);
    }

    [Fact]
    public void Analyze_ReportsInvalidStepAnnotation()
    {
        string hlsl = """
cbuffer Params : register(b0)
{
    float x = 0.5; // [Step(nope)]
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.InvalidStepAnnotation);
    }

    [Fact]
    public void Analyze_ReportsInvalidHideIfAnnotation()
    {
        string hlsl = """
cbuffer Params : register(b0)
{
    float showThing = 1.0;
    float x = 0.5; // [HideIf(>=)]
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.InvalidHideIfAnnotation);
    }

    [Fact]
    public void Analyze_ReportsEmptyMediaLabel()
    {
        string hlsl = """
Texture2D tex : register(t0); // [Media("")]

cbuffer Params : register(b0)
{
    float x = 0.5;
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.EmptyResourceLabel);
    }

    [Fact]
    public void Analyze_ReportsInvalidAnnotationSyntax()
    {
        string hlsl = """
cbuffer Params : register(b0)
{
    float x = 0.5; // [Range(0, 1)
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.InvalidAnnotationSyntax);
    }
}