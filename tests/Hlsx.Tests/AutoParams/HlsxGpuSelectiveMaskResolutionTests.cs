using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxGpuSelectiveMaskResolutionTests
{
    [Fact]
    public void FromSource_AllHogFunctions_UsesDedicatedCollectionMasks()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = Metrics.Gpu.Hogs.Usage(0u) + Metrics.Vram.Hogs.Usage(0u);
    uint identity = Metrics.Gpu.Hogs.Id(0u) ^ Metrics.Vram.Hogs.Id(0u);
    return float4(value.xxx, identity == 0u ? 0.0 : 1.0);
}
""";

        HlsxRuntimeMetricMask expected =
            HlsxRuntimeMetricMask.ProcessGpuHogs |
            HlsxRuntimeMetricMask.ProcessVramHogs |
            HlsxRuntimeMetricMask.ProcessHogBuffer;

        Assert.Equal(expected, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }

    [Theory]
    [InlineData("Metrics.Gpu.Hogs.Usage", HlsxRuntimeMetricMask.ProcessGpuHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    [InlineData("Metrics.Gpu.Hogs.Id", HlsxRuntimeMetricMask.ProcessGpuHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    [InlineData("Metrics.Vram.Hogs.Usage", HlsxRuntimeMetricMask.ProcessVramHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    [InlineData("Metrics.Vram.Hogs.Id", HlsxRuntimeMetricMask.ProcessVramHogs | HlsxRuntimeMetricMask.ProcessHogBuffer)]
    public void FunctionRegistry_UsesDedicatedCollectionMask(string path, HlsxRuntimeMetricMask expected)
    {
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet(path, out HlsxRuntimeMetricFunctionSpec spec));
        Assert.Equal(expected, spec.RuntimeMetricMask);
    }

    [Fact]
    public void FromGlobalName_DoesNotTreatFunctionsAsScalarGlobals()
    {
        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromGlobalName("Metrics.Gpu.Hogs.Usage"));
        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromGlobalName("Metrics.Vram.Hogs.Id"));
    }
}
