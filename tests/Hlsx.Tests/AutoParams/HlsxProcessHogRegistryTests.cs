using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxProcessHogRegistryTests
{
    [Theory]
    [InlineData("Metrics.Cpu.Hogs", GlobalParamId.CpuHogCount, HlsxRuntimeMetricMask.ProcessCpuHogs)]
    [InlineData("Metrics.Ram.Hogs", GlobalParamId.RamHogCount, HlsxRuntimeMetricMask.ProcessRamHogs)]
    [InlineData("Metrics.Gpu.Hogs", GlobalParamId.GpuHogCount, HlsxRuntimeMetricMask.ProcessGpuHogs)]
    [InlineData("Metrics.Vram.Hogs", GlobalParamId.VramHogCount, HlsxRuntimeMetricMask.ProcessVramHogs)]
    public void HogFamily_RegistersScalarSummaryAndDynamicEntryFunctions(string familyPath, GlobalParamId countId, HlsxRuntimeMetricMask familyMask)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(familyPath + ".Count", out GlobalParamSpec count));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(familyPath + ".TotalUsage", out GlobalParamSpec total));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(familyPath + ".OtherUsage", out GlobalParamSpec other));

        Assert.Equal(countId, count.Id);
        Assert.Equal(HlsxValueDomain.Count, count.ValueDomain);
        Assert.Equal(familyMask, count.RuntimeMetricMask);
        Assert.Equal(familyMask, total.RuntimeMetricMask);
        Assert.Equal(familyMask, other.RuntimeMetricMask);

        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet(familyPath + ".Usage", out HlsxRuntimeMetricFunctionSpec usage));
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet(familyPath + ".Pid", out HlsxRuntimeMetricFunctionSpec pid));
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet(familyPath + ".Id", out HlsxRuntimeMetricFunctionSpec id));

        HlsxRuntimeMetricMask expectedFunctionMask = familyMask | HlsxRuntimeMetricMask.ProcessHogBuffer;
        Assert.Equal(expectedFunctionMask, usage.RuntimeMetricMask);
        Assert.Equal(expectedFunctionMask, pid.RuntimeMetricMask);
        Assert.Equal(expectedFunctionMask, id.RuntimeMetricMask);
    }

    [Theory]
    [InlineData("Metrics.Cpu.Hog0")]
    [InlineData("Metrics.Ram.Hog0")]
    [InlineData("Metrics.Gpu.Hog0")]
    [InlineData("Metrics.Vram.Hog0")]
    [InlineData("Metrics.Cpu.Hog0.Usage")]
    public void NumberedHogAliases_AreNotRegistered(string path)
    {
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out _));
        Assert.False(HlsxRuntimeMetricFunctionRegistry.TryGet(path, out _));
    }
}
