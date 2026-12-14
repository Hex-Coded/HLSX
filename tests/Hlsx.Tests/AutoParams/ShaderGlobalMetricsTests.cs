using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class ShaderGlobalMetricsTests
{
    [Theory]
    [InlineData("Metrics.Cpu.Cores.Count", "uint")]
    [InlineData("Metrics.Cpu.Cores.PhysicalCount", "uint")]
    [InlineData("Metrics.Cpu.Sockets.Count", "uint")]
    [InlineData("Metrics.Ram.Slots.Count", "uint")]
    [InlineData("Metrics.Ram.Slots.PopulatedCount", "uint")]
    [InlineData("Metrics.Ram.Slots.InstalledSlotMask", "uint")]
    [InlineData("Metrics.Ram.CommitUsage", "float")]
    [InlineData("Metrics.Ram.CommitPeakUsage", "float")]
    [InlineData("Metrics.Gpu.HeatAvailable", "uint")]
    [InlineData("Metrics.Gpu.Heat", "float")]
    [InlineData("Metrics.Gpu.PowerWatts", "float")]
    [InlineData("Metrics.Gpu.FanRpm", "float")]
    public void FinalMetricValues_AreRegistered(string path, string type)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec spec));
        Assert.Equal(type, spec.HlslType);
    }

    [Theory]
    [InlineData("Metrics.Cpu.Heat")]
    [InlineData("Metrics.Cpu.HeatAvailable")]
    [InlineData("Metrics.Ram.InstalledSlotMask")]
    [InlineData("Metrics.Cpu.VirtualCoreCount")]
    [InlineData("Metrics.Cpu.CoreUsage")]
    public void RetiredMetricPaths_AreNotRegistered(string path)
    {
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out _));
        Assert.False(HlsxRuntimeMetricFunctionRegistry.TryGet(path, out _));
    }

    [Fact]
    public void GlobalParamId_ContainsGpuHeatWithoutRetiredHeatAliases()
    {
        HashSet<string> names = Enum.GetNames<GlobalParamId>().ToHashSet(StringComparer.Ordinal);

        Assert.Contains("GpuHeatAvailable", names);
        Assert.Contains("GpuHeat", names);
        Assert.DoesNotContain("HasHeatCpu", names);
        Assert.DoesNotContain("HasHeatGpu", names);
        Assert.DoesNotContain("HeatCpu", names);
        Assert.DoesNotContain("HeatGpu", names);
    }
}
