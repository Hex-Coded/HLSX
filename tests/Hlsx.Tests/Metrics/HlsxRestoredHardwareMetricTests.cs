using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.Metrics;

public sealed class HlsxRestoredHardwareMetricTests
{
    [Fact]
    public void Registry_RestoresHardwareMetricContracts()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.RamInstalledSlotMask, out GlobalParamSpec installedMask));
        Assert.Equal("Metrics.Ram.Slots.InstalledSlotMask", installedMask.ShaderPath);
        Assert.Equal("uint", installedMask.HlslType);
        Assert.Equal(HlsxValueDomain.BitMask, installedMask.ValueDomain);

        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.GpuHeatAvailable, out GlobalParamSpec heatAvailable));
        Assert.Equal("Metrics.Gpu.HeatAvailable", heatAvailable.ShaderPath);
        Assert.Equal("uint", heatAvailable.HlslType);
        Assert.Equal(HlsxValueDomain.Availability, heatAvailable.ValueDomain);

        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.GpuHeat, out GlobalParamSpec heat));
        Assert.Equal("Metrics.Gpu.Heat", heat.ShaderPath);
        Assert.Equal("float", heat.HlslType);
        Assert.Equal(HlsxValueDomain.Normalized, heat.ValueDomain);
    }
}
