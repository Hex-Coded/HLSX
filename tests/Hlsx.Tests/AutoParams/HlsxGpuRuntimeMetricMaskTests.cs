using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxGpuRuntimeMetricMaskTests
{
    [Fact]
    public void Registry_MapsScalarGpuAndVramFamiliesToDedicatedRuntimeMasks()
    {
        Assert.Equal(HlsxRuntimeMetricMask.Gpu, ShaderGlobalParamRegistry.RuntimeMetricMaskOf("Metrics.Gpu.Usage"));
        Assert.Equal(HlsxRuntimeMetricMask.Gpu, ShaderGlobalParamRegistry.RuntimeMetricMaskOf("Metrics.Gpu.Heat"));
        Assert.Equal(HlsxRuntimeMetricMask.Vram, ShaderGlobalParamRegistry.RuntimeMetricMaskOf("Metrics.Vram.Usage"));
    }

    [Fact]
    public void FunctionRegistry_MapsGpuAndVramHogsToDedicatedCollectionMasks()
    {
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet("Metrics.Gpu.Hogs.Usage", out HlsxRuntimeMetricFunctionSpec gpu));
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet("Metrics.Vram.Hogs.Usage", out HlsxRuntimeMetricFunctionSpec vram));

        Assert.Equal(HlsxRuntimeMetricMask.ProcessGpuHogs | HlsxRuntimeMetricMask.ProcessHogBuffer, gpu.RuntimeMetricMask);
        Assert.Equal(HlsxRuntimeMetricMask.ProcessVramHogs | HlsxRuntimeMetricMask.ProcessHogBuffer, vram.RuntimeMetricMask);
    }
}
