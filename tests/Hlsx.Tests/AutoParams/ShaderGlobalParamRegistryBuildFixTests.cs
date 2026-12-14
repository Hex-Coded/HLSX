using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class ShaderGlobalParamRegistryBuildFixTests
{
    [Fact]
    public void Registry_ContainsRestoredGpuHeatAndRamSlotMaskContracts()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.HeatAvailable", out GlobalParamSpec heatAvailable));
        Assert.Equal(GlobalParamId.GpuHeatAvailable, heatAvailable.Id);
        Assert.Equal("uint", heatAvailable.HlslType);
        Assert.Equal(HlsxRuntimeMetricMask.Gpu, heatAvailable.RuntimeMetricMask);
        Assert.Equal(HlsxValueDomain.Availability, heatAvailable.ValueDomain);

        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.Heat", out GlobalParamSpec heat));
        Assert.Equal(GlobalParamId.GpuHeat, heat.Id);
        Assert.Equal("float", heat.HlslType);
        Assert.Equal(HlsxRuntimeMetricMask.Gpu, heat.RuntimeMetricMask);
        Assert.Equal(HlsxValueDomain.Normalized, heat.ValueDomain);

        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Ram.Slots.InstalledSlotMask", out GlobalParamSpec installedSlotMask));
        Assert.Equal(GlobalParamId.RamInstalledSlotMask, installedSlotMask.Id);
        Assert.Equal("uint", installedSlotMask.HlslType);
        Assert.Equal(HlsxRuntimeMetricMask.Ram, installedSlotMask.RuntimeMetricMask);
        Assert.Equal(HlsxValueDomain.BitMask, installedSlotMask.ValueDomain);
    }
}
