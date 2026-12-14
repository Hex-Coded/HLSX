using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxFlatStorageMetricAliasRewriterTests
{
    [Fact]
    public void Rewrite_RewritesCanonicalScalarMetricPaths()
    {
        const string source = """
float cpuValue = Metrics.Cpu.Usage - Metrics.Cpu.Self;
float ramValue = Metrics.Ram.Usage + Metrics.Ram.Self + Metrics.Ram.CommitUsage + Metrics.Ram.CommitPeakUsage;
float gpuValue = Metrics.Gpu.Usage + Metrics.Gpu.Heat;
float netValue = Metrics.Net.Available + Metrics.Net.Up + Metrics.Net.Down;
""";

        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.DoesNotContain("Metrics.", rewritten, StringComparison.Ordinal);
        Assert.Contains("float cpuValue = _cpu - _cpuSelf;", rewritten, StringComparison.Ordinal);
        Assert.Contains("float ramValue = _ram + _ramSelf + _ramCommit + _ramCommitPeak;", rewritten, StringComparison.Ordinal);
        Assert.Contains("float gpuValue = _gpu + _gpuHeat;", rewritten, StringComparison.Ordinal);
        Assert.Contains("float netValue = _hasNet + _netUp + _netDown;", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void Rewrite_LeavesDynamicCollectionCallsForFunctionLoweringStage()
    {
        const string source = """
float a = Metrics.Cpu.Cores.Usage(0u);
float b = Metrics.Cpu.Hogs.Usage(0u);
float c = Metrics.Ram.Slots.CapacityMegabytes(0u);
""";

        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Equal(source, rewritten);
    }

    [Fact]
    public void Rewrite_DoesNotRewriteNestedMemberAccessBeforeMetrics()
    {
        const string source = """
float a = wrapper.Metrics.Cpu.Usage;
float b = wrapper . Metrics . Cpu . Usage;
float c = Metrics.Cpu.Usage;
""";

        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Contains("wrapper.Metrics.Cpu.Usage", rewritten, StringComparison.Ordinal);
        Assert.Contains("wrapper . Metrics . Cpu . Usage", rewritten, StringComparison.Ordinal);
        Assert.Contains("float c = _cpu;", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void Rewrite_DoesNotRewriteLongerMemberPathAfterMetric()
    {
        const string source = """
float a = Metrics.Cpu.Usage.extra;
float b = Metrics.Cpu.UsageExtra;
float c = Metrics.Cpu.Usage;
""";

        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Contains("Metrics.Cpu.Usage.extra", rewritten, StringComparison.Ordinal);
        Assert.Contains("Metrics.Cpu.UsageExtra", rewritten, StringComparison.Ordinal);
        Assert.Contains("float c = _cpu;", rewritten, StringComparison.Ordinal);
    }
}
