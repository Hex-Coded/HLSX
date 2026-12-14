using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Language.Tests;

public sealed class HlsxDiagnosticTests
{
    [Fact]
    public void Analyze_ReportsDuplicateTextureSlots()
    {
        string hlsl = """
Texture2D mediaA : register(t0); // [Media("Layer A")]
Texture2D mediaB : register(t0); // [Media("Layer B")]

cbuffer Params : register(b0)
{
    float split = 0.5;
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.DuplicateResourceSlot);
    }

    [Fact]
    public void Analyze_ReportsUnsupportedSourceReflectionParameterType()
    {
        string hlsl = """
cbuffer Params : register(b0)
{
    float4x4 transform;
    float amount = 1.0;
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.UnsupportedParameterType);
        Assert.Contains(doc.Parameters, p => p.Name == "amount");
        Assert.DoesNotContain(doc.Parameters, p => p.Name == "transform");
    }
}