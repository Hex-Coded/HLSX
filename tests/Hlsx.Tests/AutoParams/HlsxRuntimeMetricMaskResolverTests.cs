using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxRuntimeMetricMaskResolverTests
{
    [Fact]
    public void FromSource_ReturnsNone_ForNullEmptyOrWhitespace()
    {
        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromSource(null));
        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromSource(""));
        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromSource("   "));
    }

    [Fact]
    public void FromSource_DetectsCanonicalScalarFamilies()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value =
        Metrics.Cpu.Usage +
        Metrics.Cpu.Self +
        Metrics.Gpu.Heat +
        Metrics.Ram.CommitUsage +
        Metrics.Vram.Usage +
        Metrics.Battery.Level +
        Metrics.Net.Down;

    return value.xxxx;
}
""";

        HlsxRuntimeMetricMask expected =
            HlsxRuntimeMetricMask.Cpu |
            HlsxRuntimeMetricMask.ProcessSelf |
            HlsxRuntimeMetricMask.Gpu |
            HlsxRuntimeMetricMask.Ram |
            HlsxRuntimeMetricMask.Vram |
            HlsxRuntimeMetricMask.Battery |
            HlsxRuntimeMetricMask.Network;

        Assert.Equal(expected, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }

    [Fact]
    public void FromSource_DetectsDynamicCollectionFamiliesAndTransport()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value =
        Metrics.Cpu.Cores.Usage(0u) +
        Metrics.Cpu.Hogs.Usage(0u) +
        Metrics.Ram.Slots.CapacityMegabytes(0u) +
        Metrics.Ram.Hogs.Usage(0u) +
        Metrics.Gpu.Hogs.Usage(0u) +
        Metrics.Vram.Hogs.Usage(0u);

    return value.xxxx;
}
""";

        HlsxRuntimeMetricMask expected =
            HlsxRuntimeMetricMask.CpuCores |
            HlsxRuntimeMetricMask.Ram |
            HlsxRuntimeMetricMask.ProcessCpuHogs |
            HlsxRuntimeMetricMask.ProcessRamHogs |
            HlsxRuntimeMetricMask.ProcessGpuHogs |
            HlsxRuntimeMetricMask.ProcessVramHogs |
            HlsxRuntimeMetricMask.ProcessHogBuffer;

        Assert.Equal(expected, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }

    [Fact]
    public void FromSource_DoesNotRecognizeRetiredNumberedAliases()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = Metrics.Cpu.Core0 + Metrics.Cpu.Hog0 + Metrics.Ram.Hog0 + Metrics.Gpu.Hog0 + Metrics.Vram.Hog0;
    return value.xxxx;
}
""";

        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }

    [Fact]
    public void FromSource_IgnoresCommentsAndLongerIdentifiers()
    {
        const string source = """
// Metrics.Gpu.Hogs.Usage(0u)
/* Metrics.Cpu.Usage */
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = Metrics.Cpu.UsageFake + wrapper.Metrics.Ram.Usage;
    return value.xxxx;
}
""";

        Assert.Equal(HlsxRuntimeMetricMask.None, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }

    [Fact]
    public void FromSource_AllowsWhitespaceAroundScalarPathDots()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float a = Metrics . Cpu . Usage;
    float b = Metrics
        .
        Ram
        .
        Self;

    return float4(a + b, 0.0, 0.0, 1.0);
}
""";

        Assert.Equal(HlsxRuntimeMetricMask.Cpu | HlsxRuntimeMetricMask.ProcessSelf, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }
}
