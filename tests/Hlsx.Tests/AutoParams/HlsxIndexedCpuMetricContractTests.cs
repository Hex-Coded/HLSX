using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxIndexedCpuMetricContractTests
{
    [Fact]
    public void Registry_ContainsTopologyCountsAndNoLegacyCoreLeaves()
    {
        Assert.Equal(GlobalParamId.CpuSocketCount, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Cpu.Sockets.Count"));
        Assert.Equal(GlobalParamId.CpuCoreCount, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Cpu.Cores.PhysicalCount"));
        Assert.Equal(GlobalParamId.CpuVirtualCoreCount, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Cpu.Cores.Count"));

        for(int i = 0; i < 16; i++)
            Assert.Equal(GlobalParamId.None, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Cpu.Core" + i));
    }

    [Fact]
    public void CoreUsageFunction_RewritesToStructuredBufferBoundedHelper()
    {
        const string source = "float value = Metrics.Cpu.Cores.Usage(index);";

        string rewritten = HlsxRuntimeMetricFunctionTransform.Rewrite(source, out bool used);

        Assert.True(used);
        Assert.Contains("Hlsx_Cpu_Cores_Usage(index)", rewritten, StringComparison.Ordinal);
        Assert.Contains("index >= _cpuVirtualCoreCount", rewritten, StringComparison.Ordinal);
        Assert.Contains($"{HlsxRuntimeHogLayout.BufferName}[{HlsxRuntimeHogLayout.CpuCoreOffset}u + index]", rewritten, StringComparison.Ordinal);
        Assert.Contains($"register(t{HlsxRuntimeHogLayout.BufferTextureSlot})", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreUsageFunction_RequestsCpuCoreMetricsVirtualCountAndCollectionTransport()
    {
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build("float value = Metrics.Cpu.Cores.Usage(3u);");

        Assert.Equal(HlsxRuntimeMetricMask.CpuCores | HlsxRuntimeMetricMask.ProcessHogBuffer, usage.RuntimeMetrics);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.CpuVirtualCoreCount));
    }

    [Fact]
    public void CoreUsageFunction_HasOneCanonicalRegisteredDefinition()
    {
        HlsxRuntimeMetricFunctionSpec function = HlsxRuntimeMetricFunctionRegistry.CpuCoreUsage;

        Assert.Equal("Metrics.Cpu.Cores.Usage", function.Path);
        Assert.Equal("float Metrics.Cpu.Cores.Usage(uint index)", function.Signature);
        Assert.Contains(GlobalParamId.CpuVirtualCoreCount, function.RequiredGlobalIds);
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet("Metrics.Cpu.Cores.Usage", out HlsxRuntimeMetricFunctionSpec registered));
        Assert.Same(function, registered);
        Assert.False(HlsxRuntimeMetricFunctionRegistry.TryResolve("Usage", out _));
    }
}
