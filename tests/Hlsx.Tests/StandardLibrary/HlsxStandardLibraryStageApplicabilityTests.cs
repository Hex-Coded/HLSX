using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Editor.Intellisense;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests.StandardLibrary;

public sealed class HlsxStandardLibraryStageApplicabilityTests
{
    [Fact]
    public void AaAutomaticSoftnessOverloadsRequirePixelDerivatives()
    {
        AssertRestricted("AA.Fill", 1);
        AssertRestricted("AA.Stroke", 2);
        AssertRestricted("AA.Outline", 2);
        AssertUnrestricted("AA.Fill", 2);
        AssertUnrestricted("AA.Stroke", 3);
        AssertUnrestricted("AA.Outline", 3);
    }

    [Fact]
    public void VertexStageRejectsAutomaticSoftnessAaOverload()
    {
        const string source = """
VertexData Deform(VertexData vertex) // [Vertex]
{
    float distance = vertex.Local.x;
    float mask = AA.Fill(distance);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return float4(1.0, 1.0, 1.0, 1.0);
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        HlsxDiagnostic diagnostic = Assert.Single(document.Diagnostics.Where(diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable));
        Assert.Contains("AA.Fill", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("Vertex", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("Derivatives", diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void VertexReachabilityFlowsThroughUserHelperFunctions()
    {
        const string source = """
float ResolveMask(float distance)
{
    return AA.Fill(distance);
}
VertexData Deform(VertexData vertex) // [Vertex]
{
    float mask = ResolveMask(vertex.Local.x);
    vertex.Color *= mask;
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable && diagnostic.Message.Contains("AA.Fill", StringComparison.Ordinal));
    }

    [Fact]
    public void SharedPixelAndVertexHelperStillRejectsPixelOnlyOverload()
    {
        const string source = """
float ResolveMask(float distance)
{
    return AA.Fill(distance);
}
VertexData Deform(VertexData vertex) // [Vertex]
{
    vertex.Color *= ResolveMask(vertex.Local.x);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return float4(ResolveMask(pixel.Local.x).xxx, 1.0);
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable && diagnostic.Message.Contains("Vertex", StringComparison.Ordinal));
    }

    [Fact]
    public void VertexReachabilityResolvesSameArityHelperOverloadByExactParameterType()
    {
        const string source = """
float ResolveMask(float distance)
{
    return AA.Fill(distance);
}
float ResolveMask(float2 distance)
{
    return distance.x;
}
float UseMask(float distance)
{
    return ResolveMask(distance);
}
VertexData Deform(VertexData vertex) // [Vertex]
{
    vertex.Color *= UseMask(vertex.Local.x);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable && diagnostic.Message.Contains("AA.Fill", StringComparison.Ordinal));
    }

    [Fact]
    public void VertexReachabilityResolvesSameArityHelperOverloadFromTypedLocalVariable()
    {
        const string source = """
float ResolveMask(float distance)
{
    return AA.Fill(distance);
}
float ResolveMask(float2 distance)
{
    return distance.x;
}
float UseMask(float distance)
{
    float localDistance = distance;
    return ResolveMask(localDistance);
}
VertexData Deform(VertexData vertex) // [Vertex]
{
    vertex.Color *= UseMask(vertex.Local.x);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable && diagnostic.Message.Contains("AA.Fill", StringComparison.Ordinal));
    }

    [Fact]
    public void VertexReachabilityDoesNotMarkSiblingSameArityOverloadWhenTypedLocalSelectsSafeHelper()
    {
        const string source = """
float ResolveMask(float distance)
{
    return AA.Fill(distance);
}
float ResolveMask(float2 distance)
{
    return distance.x;
}
float UseMask(float2 distance)
{
    float2 localDistance = distance;
    return ResolveMask(localDistance);
}
VertexData Deform(VertexData vertex) // [Vertex]
{
    vertex.Color *= UseMask(vertex.Local);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
    }

    [Fact]
    public void VertexReachabilityDoesNotMarkSiblingSameArityOverloadWhenExactParameterTypeSelectsSafeHelper()
    {
        const string source = """
float ResolveMask(float distance)
{
    return AA.Fill(distance);
}
float ResolveMask(float2 distance)
{
    return distance.x;
}
float UseMask(float2 distance)
{
    return ResolveMask(distance);
}
VertexData Deform(VertexData vertex) // [Vertex]
{
    vertex.Color *= UseMask(vertex.Local);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
    }

    [Fact]
    public void ExplicitSoftnessAaOverloadsAreValidInVertexReachableCodeAndDoNotInjectDerivatives()
    {
        const string source = """
VertexData Deform(VertexData vertex) // [Vertex]
{
    float distance = vertex.Local.x;
    float fill = AA.Fill(distance, 0.01);
    float stroke = AA.Stroke(distance, 0.02, 0.01);
    float outline = AA.Outline(distance, 0.03, 0.01);
    vertex.Color *= fill + stroke + outline;
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.DoesNotContain("fwidth(", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _AA_Fill(float distance, float softness)", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _AA_Stroke(float distance, float width, float softness)", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _AA_Outline(float distance, float width, float softness)", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("float _AA_Fill(float distance)\n", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("float _AA_Stroke(float distance, float width)\n", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("float _AA_Outline(float distance, float width)\n", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void PixelStageAutomaticSoftnessStillInjectsDerivativeImplementation()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float distance = pos.x;
    return float4(AA.Fill(distance).xxx, 1.0);
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.Contains("fwidth(distance)", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _AA_Fill(float distance)", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("float _AA_Fill(float distance, float softness)", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void SignatureHelpExposesStageAndCapabilityMetadata()
    {
        HlsxEditorIntellisenseService service = new();
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { float x = AA.Fill(";
        HlsxSignatureHelpResult result = Assert.IsType<HlsxSignatureHelpResult>(service.GetSignatureHelp(source, source.Length));
        Assert.Contains("Stage availability", result.Documentation, StringComparison.Ordinal);
        Assert.Contains("Stages: Pixel", result.Documentation, StringComparison.Ordinal);
        Assert.Contains("Requires: Derivatives", result.Documentation, StringComparison.Ordinal);
        Assert.Contains("Stages: Vertex, Pixel, Compute", result.Documentation, StringComparison.Ordinal);
    }

    static void AssertRestricted(string path, int parameterCount)
    {
        Assert.True(HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol));
        HlsxStandardLibraryOverload overload = Assert.Single(symbol!.Overloads.Where(overload => overload.ParameterCount == parameterCount));
        Assert.Equal(HlsxShaderStageMask.Pixel, overload.AllowedStages);
        Assert.Equal(HlsxShaderCapability.Derivatives, overload.RequiredCapabilities);
    }

    static void AssertUnrestricted(string path, int parameterCount)
    {
        Assert.True(HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol));
        HlsxStandardLibraryOverload overload = Assert.Single(symbol!.Overloads.Where(overload => overload.ParameterCount == parameterCount));
        Assert.Equal(HlsxShaderStageMask.AllStages, overload.AllowedStages);
        Assert.Equal(HlsxShaderCapability.None, overload.RequiredCapabilities);
    }

    [Fact]
    public void ApplicabilityFormatterExposesCompactPerOverloadContractForTooling()
    {
        Assert.True(HlsxStandardLibraryRegistry.TryGetSymbol("AA.Fill", out HlsxStandardLibrarySymbol? symbol));
        Assert.True(HlsxStandardLibraryApplicabilityText.HasExplicitApplicability(symbol));
        Assert.Equal("Stages: Pixel; Requires: Derivatives", HlsxStandardLibraryApplicabilityText.Describe(symbol!.Overloads[0]));
        Assert.Equal("Stages: Vertex, Pixel, Compute", HlsxStandardLibraryApplicabilityText.Describe(symbol.Overloads[1]));
    }

    [Fact]
    public void VertexReachabilityFlowsThroughQualifiedNamespacedHelperFunctions()
    {
        const string source = """
namespace Geometry.Tools
{
    float ResolveMask(float distance)
    {
        return AA.Fill(distance);
    }
}

VertexData Deform(VertexData vertex) // [Vertex]
{
    vertex.Color *= Geometry.Tools.ResolveMask(vertex.Local.x);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable && diagnostic.Message.Contains("AA.Fill", StringComparison.Ordinal));
    }

    [Fact]
    public void QualifiedNamespaceReachabilityDoesNotStealShadowedValueMemberCalls()
    {
        const string source = """
namespace Geometry.Tools
{
    float ResolveMask(float distance)
    {
        return AA.Fill(distance);
    }
}

struct ToolSet
{
    float ResolveMask(float distance) { return distance; }
}

struct GeometryRoot
{
    ToolSet Tools;
}

VertexData Deform(VertexData vertex) // [Vertex]
{
    GeometryRoot Geometry;
    vertex.Color *= Geometry.Tools.ResolveMask(vertex.Local.x);
    return vertex;
}
float4 main(PixelData pixel) : SV_TARGET
{
    return pixel.Color;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
    }

}
