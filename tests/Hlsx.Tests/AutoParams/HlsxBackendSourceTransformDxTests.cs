using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxBackendSourceTransformDxTests
{
    [Fact]
    public void ForFlatStorageBackend_RewritesScalarMetricsAndDynamicCollectionCalls()
    {
        const string source = """
float CpuTotalRaw()
{
    float withoutSelf = saturate(Metrics.Cpu.Usage - Metrics.Cpu.Self);
    float core = Metrics.Cpu.Cores.Usage(0u);
    float cpuHog = Metrics.Cpu.Hogs.Usage(0u);
    float ramHog = Metrics.Ram.Hogs.Usage(0u);
    return saturate(core + cpuHog + ramHog + Metrics.Net.Down + withoutSelf);
}
""";

        HlsxBackendSource prepared = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Contains("_cpu - _cpuSelf", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("_netDown", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Cpu_Cores_Usage(0u)", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Cpu_Hogs_Usage(0u)", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Ram_Hogs_Usage(0u)", prepared.Source, StringComparison.Ordinal);
        Assert.Contains($"StructuredBuffer<uint4> {HlsxRuntimeHogLayout.BufferName}", prepared.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Metrics.", prepared.Source, StringComparison.Ordinal);

        HlsxRuntimeMetricMask expected =
            HlsxRuntimeMetricMask.Cpu |
            HlsxRuntimeMetricMask.ProcessSelf |
            HlsxRuntimeMetricMask.CpuCores |
            HlsxRuntimeMetricMask.ProcessCpuHogs |
            HlsxRuntimeMetricMask.ProcessRamHogs |
            HlsxRuntimeMetricMask.ProcessHogBuffer |
            HlsxRuntimeMetricMask.Network;

        Assert.Equal(expected, prepared.RequiredMetricMask);
    }

    [Fact]
    public void ForFlatStorageBackend_DoesNotLowerRetiredNumberedAliases()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float x = Metrics.Cpu.Core0 + Metrics.Cpu.Hog0 + Metrics.Ram.Hog0;
    return float4(x.xxx, 1.0);
}
""";

        HlsxBackendSource prepared = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Contains("Metrics.Cpu.Core0", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Metrics.Cpu.Hog0", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Metrics.Ram.Hog0", prepared.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Hlsx_Cpu_Cores_Usage", prepared.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Hlsx_Cpu_Hogs_Usage", prepared.Source, StringComparison.Ordinal);
        Assert.Equal(HlsxRuntimeMetricMask.None, prepared.RequiredMetricMask);
    }
}
