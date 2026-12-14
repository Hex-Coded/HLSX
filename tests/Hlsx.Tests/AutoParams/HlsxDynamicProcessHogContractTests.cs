using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxDynamicProcessHogContractTests
{
    [Theory]
    [InlineData("Cpu", HlsxRuntimeMetricMask.ProcessCpuHogs)]
    [InlineData("Ram", HlsxRuntimeMetricMask.ProcessRamHogs)]
    [InlineData("Gpu", HlsxRuntimeMetricMask.ProcessGpuHogs)]
    [InlineData("Vram", HlsxRuntimeMetricMask.ProcessVramHogs)]
    public void HogFamiliesExposeFinalDynamicSurface(string family, HlsxRuntimeMetricMask familyMask)
    {
        string prefix = $"Metrics.{family}.Hogs";
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(prefix + ".Count", out GlobalParamSpec count));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(prefix + ".TotalUsage", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(prefix + ".OtherUsage", out _));
        Assert.Equal(familyMask, count.RuntimeMetricMask);

        foreach(string method in new[] { "Usage", "Pid", "Id", "IndexOfPid", "IndexOfId", "UsageByPid", "UsageById" })
        {
            Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet(prefix + "." + method, out HlsxRuntimeMetricFunctionSpec spec));
            Assert.True((spec.RuntimeMetricMask & familyMask) != 0);
            Assert.True((spec.RuntimeMetricMask & HlsxRuntimeMetricMask.ProcessHogBuffer) != 0);
        }
    }

    [Fact]
    public void Rewrite_InjectsOneGenericStructuredBufferAndDynamicLookupLoops()
    {
        const string source = "float a = Metrics.Cpu.Hogs.Usage(i); float b = Metrics.Gpu.Hogs.UsageByPid(pid); uint id = Metrics.Vram.Hogs.Id(i);";
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Contains("StructuredBuffer<uint4> Hlsx_RuntimeCollections", result.Source, StringComparison.Ordinal);
        Assert.Equal(1, Count(result.Source, "register(t126)"));
        Assert.Contains("[loop]", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("[ForceUnroll]", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Cpu_Hogs_Usage(i)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Gpu_Hogs_UsageByPid(pid)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Vram_Hogs_Id(i)", result.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Rewrite_RejectsUserT126WhenCollectionMethodsAreUsed()
    {
        const string source = "Texture2D userTex : register(t126); float x = Metrics.Ram.Hogs.Usage(0u);";
        Assert.Throws<InvalidOperationException>(() => HlsxBackendSourceTransform.ForFlatStorageBackend(source));
    }

    static int Count(string source, string value)
    {
        int count = 0;
        int start = 0;

        while((start = source.IndexOf(value, start, StringComparison.Ordinal)) >= 0)
        {
            count++;
            start += value.Length;
        }

        return count;
    }
}
