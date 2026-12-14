using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxGpuBroadFamilyMaskTests
{
    [Theory]
    [InlineData("Metrics.Gpu.Usage")]
    [InlineData("Metrics.Gpu.Available")]
    [InlineData("Metrics.Gpu.Self")]
    [InlineData("Metrics.Gpu.Graphics")]
    [InlineData("Metrics.Gpu.Compute")]
    [InlineData("Metrics.Gpu.Copy")]
    [InlineData("Metrics.Gpu.VideoDecode")]
    [InlineData("Metrics.Gpu.VideoEncode")]
    [InlineData("Metrics.Gpu.VideoProcessing")]
    [InlineData("Metrics.Gpu.HeatAvailable")]
    [InlineData("Metrics.Gpu.Heat")]
    [InlineData("Metrics.Gpu.Power")]
    [InlineData("Metrics.Gpu.PowerWatts")]
    [InlineData("Metrics.Gpu.Fan")]
    [InlineData("Metrics.Gpu.FanRpm")]
    public void Registry_MapsEveryScalarGpuValueToGpuFamily(string path)
    {
        Assert.Equal(HlsxRuntimeMetricMask.Gpu, ShaderGlobalParamRegistry.RuntimeMetricMaskOf(path));
    }

    [Theory]
    [InlineData("Metrics.Vram.Usage")]
    [InlineData("Metrics.Vram.Available")]
    [InlineData("Metrics.Vram.Self")]
    [InlineData("Metrics.Vram.Shared")]
    [InlineData("Metrics.Vram.SelfShared")]
    public void Registry_MapsEveryScalarVramValueToVramFamily(string path)
    {
        Assert.Equal(HlsxRuntimeMetricMask.Vram, ShaderGlobalParamRegistry.RuntimeMetricMaskOf(path));
    }

    [Fact]
    public void Resolver_CombinesScalarFamiliesAndDedicatedDynamicHogFamilies()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value =
        Metrics.Gpu.Usage +
        Metrics.Gpu.Heat +
        Metrics.Vram.Usage +
        Metrics.Gpu.Hogs.Usage(0u) +
        Metrics.Vram.Hogs.Usage(0u);

    return value.xxxx;
}
""";

        HlsxRuntimeMetricMask expected =
            HlsxRuntimeMetricMask.Gpu |
            HlsxRuntimeMetricMask.Vram |
            HlsxRuntimeMetricMask.ProcessGpuHogs |
            HlsxRuntimeMetricMask.ProcessVramHogs |
            HlsxRuntimeMetricMask.ProcessHogBuffer;

        Assert.Equal(expected, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }
}
