using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests.Api;

public sealed class HlsxUvCellEdgeDistanceTests
{
    [Fact]
    public void CellEdgeDistanceIsRegisteredWithCanonicalSignature()
    {
        Assert.True(HlsxStandardLibraryRegistry.TryGetSymbol("UV.CellEdgeDistance", out HlsxStandardLibrarySymbol? symbol));
        Assert.NotNull(symbol);
        Assert.Equal(HlsxStandardLibrarySymbolKind.Function, symbol.Kind);
        Assert.Single(symbol.Signatures);
        Assert.Equal("float UV.CellEdgeDistance(float2 cellUv)", symbol.Signatures[0]);
    }

    [Fact]
    public void CellEdgeDistanceRewritesThroughStandardLibraryTransform()
    {
        string rewritten = HlsxStandardLibraryTransform.Rewrite("""
            float4 main(float4 pos : SV_POSITION) : SV_TARGET
            {
                float edgeDistance = UV.CellEdgeDistance(float2(0.25, 0.75));
                return float4(edgeDistance, edgeDistance, edgeDistance, 1.0);
            }
            """);

        Assert.Contains("float _UV_CellEdgeDistance(float2 cellUv)", rewritten);
        Assert.Contains("_UV_CellEdgeDistance(float2(0.25, 0.75))", rewritten);
        Assert.DoesNotContain("UV.CellEdgeDistance(", rewritten);
    }
}
