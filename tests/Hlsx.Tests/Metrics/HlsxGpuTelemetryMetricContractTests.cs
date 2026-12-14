using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.Metrics;

public sealed class HlsxGpuTelemetryMetricContractTests
{
    [Fact]
    public void Registry_ContainsHeatPowerAndFanTelemetry()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.HeatAvailable", out GlobalParamSpec heatAvailable));
        Assert.Equal(HlsxValueDomain.Availability, heatAvailable.ValueDomain);

        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.Heat", out GlobalParamSpec heat));
        Assert.Equal(HlsxValueDomain.Normalized, heat.ValueDomain);

        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.Power", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.PowerWatts", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.Fan", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.FanRpm", out _));
    }
}
