using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation.WebGl;
using Xunit;

namespace Hlsx.Language.Tests.Compilation.WebGl;

public sealed class HlsxWebGlSourcePreparationTests
{
    [Fact]
    public void PixelPreparationPreservesHostPackedRuntimeFieldsAndRemovesUserDefaults()
    {
        const string source = """
            cbuffer ShaderParams : register(b0) { float strength = 0.5; };
            float4 main(float4 position : SV_POSITION) : SV_TARGET { return float4(Time * strength, Size.x, 0.0, 1.0); }
            """;
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        HlsxBackendSource backend = HlsxWebGlSourcePreparation.PrepareBackend(source, document);
        string injected = HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(backend.Source, backend.Usage);
        string lowered = HlsxWebGlSourcePreparation.LowerForCompilation(injected, document.VertexStage);

        Assert.Contains("float _time;", lowered, StringComparison.Ordinal);
        Assert.Contains("float2 _Size;", lowered, StringComparison.Ordinal);
        Assert.DoesNotContain("packoffset(", lowered, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("strength =", lowered, StringComparison.Ordinal);
        Assert.Contains("float strength", lowered, StringComparison.Ordinal);
    }
}
