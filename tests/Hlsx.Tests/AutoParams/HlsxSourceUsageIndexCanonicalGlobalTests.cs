using Hlsx.Language.AutoParams;
using Xunit;
namespace Hlsx.Language.Tests.AutoParams;
public sealed class HlsxSourceUsageIndexCanonicalGlobalTests
{
    [Fact]
    public void Build_NonCanonicalMetricCasingIsNotAFrameworkGlobal()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(metrics.cpu.usage, 0.0, 0.0, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.False(usage.ReferencesGlobal(GlobalParamId.Cpu));
        Assert.Equal(HlsxRuntimeMetricMask.None, usage.RuntimeMetrics);
    }
    [Fact]
    public void Build_DirectSinAndCosOfTimeRequireOnlyTheTimeGlobal()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float wave = sin(Time) + cos(Time * 0.5);
    return float4(wave.xxx, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(usage.RequiresContinuousRendering);
    }
    [Fact]
    public void Build_BareTimeIdentifierIsNotAFrameworkGlobal()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float time = pos.x;
    return float4(frac(time), 0.0, 0.0, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.False(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.False(usage.RequiresContinuousRendering);
    }
    [Fact]
    public void Build_B0TimeParameterIsNotAFrameworkGlobal()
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
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.False(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.False(usage.RequiresContinuousRendering);
    }
    [Fact]
    public void Build_StaticShaderDoesNotRequireContinuousRendering()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(1.0, 0.0, 0.0, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.False(usage.RequiresContinuousRendering);
    }
    [Fact]
    public void Build_CanonicalTimePathInCommentDoesNotRequireContinuousRendering()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(1.0, 0.0, 0.0, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.False(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.False(usage.RequiresContinuousRendering);
    }
    [Theory]
    [InlineData("Mouse.HostPosition", GlobalParamId.MouseHostPosition)]
    [InlineData("Mouse.HostUV", GlobalParamId.MouseHostUV)]
    [InlineData("Mouse.MonitorPosition", GlobalParamId.MouseMonitorPosition)]
    [InlineData("Mouse.MonitorUV", GlobalParamId.MouseMonitorUV)]
    public void Build_LiveGlobalMouseValuesRequireContinuousRendering(string path, GlobalParamId expectedId)
    {
        string source = $"float4 main(float4 pos : SV_POSITION) : SV_TARGET {{ return float4({path}, 0.0, 1.0); }}";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.ReferencesGlobal(expectedId));
        Assert.True(usage.RequiresContinuousRendering);
    }
    [Fact]
    public void Build_RandomGlobalDoesNotRequireContinuousRendering()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float random = Rand.Global;
    return float4(random, random, random, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.RandomG));
        Assert.False(usage.RequiresContinuousRendering);
    }
}

