using System;
using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxTupleSyntaxPreservationTests
{
    [Fact]
    public void FlatStorageBackend_PreservesSlang2026TupleSyntax()
    {
        const string shader = """
float2 Build()
{
    float2 vectorCandidate = (1.0, 2.0);
    Tuple<int, float> tupleValue = (1, 2.0);
    return vectorCandidate;
}

float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    return float4(Build(), Time, 1.0);
}
""";

        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(shader);

        Assert.Contains("float2 vectorCandidate = (1.0, 2.0);", backend.Source, StringComparison.Ordinal);
        Assert.Contains("Tuple<int, float> tupleValue = (1, 2.0);", backend.Source, StringComparison.Ordinal);
        Assert.Contains("_time", backend.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("float2 vectorCandidate = float2(1.0, 2.0);", backend.Source, StringComparison.Ordinal);
    }
}
