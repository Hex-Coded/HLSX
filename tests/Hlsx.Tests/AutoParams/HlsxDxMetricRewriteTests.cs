using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxDxMetricRewriteTests
{
    [Fact]
    public void ReplacePath_RewritesCanonicalScalarAfterReturnKeyword()
    {
        const string source = """
float RawValue()
{
    return Metrics.Cpu.Usage;
}
""";

        string rewritten = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");

        Assert.Contains("return _cpu;", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Metrics.Cpu.Usage", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void ForFlatStorageBackend_RewritesFinalDynamicMetricSurface()
    {
        const string source = """
float CpuTotalRaw()
{
    float withoutSelf = saturate(Metrics.Cpu.Usage - Metrics.Cpu.Self);
    return saturate(lerp(Metrics.Cpu.Usage, withoutSelf, 1.0));
}

float CoreValue(uint index)
{
    return Metrics.Cpu.Cores.Usage(index);
}

float CpuHogValue(uint index)
{
    return Metrics.Cpu.Hogs.Usage(index);
}

float RamHogValue(uint index)
{
    return Metrics.Ram.Hogs.Usage(index);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float ramE = Metrics.Ram.Usage + Metrics.Ram.Self + Metrics.Ram.CommitUsage + Metrics.Ram.CommitPeakUsage;
    float netE = Metrics.Net.Available + Metrics.Net.Up + Metrics.Net.Down;
    float value = ramE + netE + CpuTotalRaw() + CoreValue(0u) + CpuHogValue(0u) + RamHogValue(0u);
    return float4(value.xxx, 1.0);
}
""";

        HlsxBackendSource prepared = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.DoesNotContain("Metrics.", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("_cpu - _cpuSelf", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Cpu_Cores_Usage(index)", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Cpu_Hogs_Usage(index)", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Ram_Hogs_Usage(index)", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("_ram + _ramSelf + _ramCommit + _ramCommitPeak", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("_hasNet + _netUp + _netDown", prepared.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ReplacePath_DoesNotRewriteLongerMemberPath()
    {
        const string source = """
float a = Metrics.Cpu.Usage;
float b = Metrics.Cpu.Usage.extra;
float c = Metrics.Cpu.UsageExtra;
""";

        string rewritten = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");

        Assert.Contains("float a = _cpu;", rewritten, StringComparison.Ordinal);
        Assert.Contains("Metrics.Cpu.Usage.extra", rewritten, StringComparison.Ordinal);
        Assert.Contains("Metrics.Cpu.UsageExtra", rewritten, StringComparison.Ordinal);
    }
}
