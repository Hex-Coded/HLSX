using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxRuntimeMetricContinuousRenderingTests
{
    [Theory]
    [InlineData("Metrics.Cpu.Usage", HlsxRuntimeMetricMask.Cpu)]
    [InlineData("Metrics.Gpu.Usage", HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Heat", HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Vram.Usage", HlsxRuntimeMetricMask.Vram)]
    public void Build_ScalarRuntimeMetricReference_RequiresContinuousRendering(string expression, HlsxRuntimeMetricMask expectedMask)
    {
        string source = $$"""
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = (float){{expression}};
    return float4(value.xxx, 1.0);
}
""";

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        Assert.Equal(expectedMask, usage.RuntimeMetrics);
        Assert.True(usage.RequiresContinuousRendering);
    }

    [Theory]
    [InlineData("Metrics.Cpu.Cores.Usage(0u)", HlsxRuntimeMetricMask.CpuCores | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    [InlineData("Metrics.Gpu.Hogs.Usage(0u)", HlsxRuntimeMetricMask.ProcessGpuHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    [InlineData("Metrics.Gpu.Hogs.Id(0u)", HlsxRuntimeMetricMask.ProcessGpuHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    [InlineData("Metrics.Vram.Hogs.Usage(0u)", HlsxRuntimeMetricMask.ProcessVramHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    [InlineData("Metrics.Vram.Hogs.Id(0u)", HlsxRuntimeMetricMask.ProcessVramHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    public void Build_DynamicCollectionReference_RequiresContinuousRendering(string expression, HlsxRuntimeMetricMask expectedMask)
    {
        string source = $$"""
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = (float){{expression}};
    return float4(value.xxx, 1.0);
}
""";

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        Assert.Equal(expectedMask, usage.RuntimeMetrics);
        Assert.True(usage.RequiresContinuousRendering);
    }

    [Fact]
    public void DocumentFeatures_GpuOnlyShader_RequiresRuntimeMetrics()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = Metrics.Gpu.Usage;
    return float4(value.xxx, 1.0);
}
""";

        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument(source, [], []);

        Assert.Equal(HlsxRuntimeMetricMask.Gpu, features.RuntimeMetrics);
        Assert.True(features.RequiresRuntimeMetrics);
    }

    [Fact]
    public void Build_MetricInsideComment_DoesNotRequireContinuousRendering()
    {
        const string source = """
// Metrics.Gpu.Hogs.Id(0u)
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(0.0, 0.0, 0.0, 1.0);
}
""";

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        Assert.Equal(HlsxRuntimeMetricMask.None, usage.RuntimeMetrics);
        Assert.False(usage.RequiresContinuousRendering);
    }
}
