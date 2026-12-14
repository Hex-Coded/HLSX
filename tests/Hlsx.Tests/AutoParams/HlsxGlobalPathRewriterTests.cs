using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxGlobalPathRewriterTests
{
    [Fact]
    public void RewriteGlobalsToStorageNames_RewritesCanonicalScalarMetrics()
    {
        const string source = "float x = Metrics.Cpu.Usage + Metrics.Cpu.Self + Metrics.Ram.CommitUsage;";
        string result = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Equal("float x = _cpu + _cpuSelf + _ramCommit;", result);
    }

    [Fact]
    public void FromSource_DetectsRamCommitFamily()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float a = Metrics.Ram.CommitUsage;
    float b = Metrics.Ram.CommitPeakUsage;
    return float4(a, b, 0.0, 1.0);
}
""";

        Assert.Equal(HlsxRuntimeMetricMask.Ram, HlsxRuntimeMetricMaskResolver.FromSource(source));
    }

    [Fact]
    public void RewriteGlobalsToStorageNames_DoesNotRewriteRetiredAliases()
    {
        const string source = "float x = Metrics.Cpu + Metrics.CpuSelf + Metrics.RamHog0;";
        string result = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Equal(source, result);
    }

    [Fact]
    public void RewriteGlobalsToStorageNames_DoesNotRewritePartials()
    {
        const string source = "float x = myMetrics.Cpu.Usage + Metrics.Cpu.UsageFake + Metrics.Cpu2.Usage;";
        string result = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Equal(source, result);
    }

    [Fact]
    public void RewriteGlobalsToStorageNames_LeavesDynamicFunctionsForDedicatedTransform()
    {
        const string source = "float x = Metrics.Cpu.Cores.Usage(0u) + Metrics.Gpu.Hogs.Usage(0u);";
        string result = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Equal(source, result);
    }
}
