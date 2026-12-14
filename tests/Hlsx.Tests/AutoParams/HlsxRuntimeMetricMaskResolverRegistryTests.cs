using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxRuntimeMetricMaskResolverRegistryTests
{
    [Theory]
    [InlineData("Metrics.Cpu.Usage", HlsxRuntimeMetricMask.Cpu)]
    [InlineData("Metrics.Gpu.HeatAvailable", HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Heat", HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Ram.Slots.InstalledSlotMask", HlsxRuntimeMetricMask.Ram)]
    [InlineData("Metrics.Ram.CommitUsage", HlsxRuntimeMetricMask.Ram)]
    [InlineData("Metrics.Vram.Usage", HlsxRuntimeMetricMask.Vram)]
    [InlineData("Metrics.Battery.Level", HlsxRuntimeMetricMask.Battery)]
    [InlineData("Metrics.Net.Down", HlsxRuntimeMetricMask.Network)]
    [InlineData("Metrics.Cpu.Self", HlsxRuntimeMetricMask.ProcessSelf)]
    public void FromGlobalName_ResolvesRegisteredScalarPath(string path, HlsxRuntimeMetricMask expected)
    {
        Assert.Equal(expected, HlsxRuntimeMetricMaskResolver.FromGlobalName(path));
    }

    [Theory]
    [InlineData("_cpu")]
    [InlineData("cpu")]
    [InlineData("Metrics.Cpu")]
    [InlineData("Metrics.Cpu.Core0")]
    [InlineData("Metrics.Gpu.Hog0")]
    [InlineData("Metrics.Ram.Commit")]
    [InlineData("metrics.Cpu.Usage")]
    public void FromGlobalName_RejectsStorageLegacyAndWrongCaseNames(string path)
    {
        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromGlobalName(path));
    }

    [Fact]
    public void FromGlobalNames_CombinesRegisteredScalarMasks()
    {
        HlsxRuntimeMetricMask actual = HlsxRuntimeMetricMaskResolver.FromGlobalNames(
        [
            "Metrics.Cpu.Usage",
            "Metrics.Gpu.Heat",
            "Metrics.Ram.Slots.InstalledSlotMask",
            "Metrics.Net.Down"
        ]);

        HlsxRuntimeMetricMask expected =
            HlsxRuntimeMetricMask.Cpu |
            HlsxRuntimeMetricMask.Gpu |
            HlsxRuntimeMetricMask.Ram |
            HlsxRuntimeMetricMask.Network;

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void FromSource_UsesDynamicFunctionRegistry()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = Metrics.Cpu.Cores.Usage(0u) + Metrics.Gpu.Hogs.Usage(0u);
    return value.xxxx;
}
""";

        HlsxRuntimeMetricMask expected =
            HlsxRuntimeMetricMask.CpuCores |
            HlsxRuntimeMetricMask.ProcessGpuHogs |
            HlsxRuntimeMetricMask.ProcessHogBuffer;

        Assert.Equal(expected, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }
}
