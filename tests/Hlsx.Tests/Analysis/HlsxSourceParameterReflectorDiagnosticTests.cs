using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxSourceParameterReflectorDiagnosticTests
{
    [Fact]
    public void UnsupportedParameterType_DiagnosticTargetsTheParameterName()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float4x4 modelMatrix;
};
""";
        List<HlsxDiagnostic> diagnostics = [];

        _ = HlsxSourceParameterReflector.ReflectParameters(source, diagnostics);

        HlsxDiagnostic diagnostic = Assert.Single(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.UnsupportedParameterType);
        Assert.Equal(source.IndexOf("modelMatrix", StringComparison.Ordinal), diagnostic.StartIndex);
        Assert.Equal("modelMatrix".Length, diagnostic.Length);
    }
}
