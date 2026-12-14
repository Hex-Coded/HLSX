using System;
using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxBackendSourceTransformCanonicalGlobalTests
{
    [Fact]
    public void ForFlatStorageBackend_CanonicalTimeRequiresContinuousRendering()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(frac(Time), 0.0, 0.0, 1.0);
}
""";

        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.True(result.RequiresContinuousRendering);
        Assert.Contains("_time", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Time", result.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ForFlatStorageBackend_DoesNotRewriteUserTimeParameter()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float time;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(time, 0.0, 0.0, 1.0);
}
""";

        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Contains("float time;", result.Source, StringComparison.Ordinal);
        Assert.Contains("float4(time,", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("_time", result.Source, StringComparison.Ordinal);
        Assert.False(result.RequiresContinuousRendering);
    }

    [Fact]
    public void ForFlatStorageBackend_StaticShaderDoesNotRequireContinuousRendering()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(1.0, 0.0, 0.0, 1.0);
}
""";

        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.False(result.RequiresContinuousRendering);
    }
}