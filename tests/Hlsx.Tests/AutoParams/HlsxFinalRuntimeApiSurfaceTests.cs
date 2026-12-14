using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxFinalRuntimeApiSurfaceTests
{
    [Theory]
    [InlineData("Cpu")]
    [InlineData("Ram")]
    [InlineData("Gpu")]
    [InlineData("Vram")]
    public void EveryHogFamily_ExposesSummaryIdentityAndLookupSurface(string family)
    {
        string prefix = $"Metrics.{family}.Hogs";

        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(prefix + ".Count", out GlobalParamSpec count));
        Assert.Equal("uint", count.HlslType);
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(prefix + ".TotalUsage", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(prefix + ".OtherUsage", out _));

        AssertFunction(prefix + ".Usage", $"float {prefix}.Usage(uint index)");
        AssertFunction(prefix + ".Pid", $"uint {prefix}.Pid(uint index)");
        AssertFunction(prefix + ".Id", $"uint {prefix}.Id(uint index)");
        AssertFunction(prefix + ".IndexOfPid", $"int {prefix}.IndexOfPid(uint pid)");
        AssertFunction(prefix + ".IndexOfId", $"int {prefix}.IndexOfId(uint id)");
        AssertFunction(prefix + ".UsageByPid", $"float {prefix}.UsageByPid(uint pid)");
        AssertFunction(prefix + ".UsageById", $"float {prefix}.UsageById(uint id)");
    }

    [Theory]
    [InlineData("Ram")]
    [InlineData("Vram")]
    public void MemoryHogFamilies_ExposeMegabyteAndGigabyteMethods(string family)
    {
        string prefix = $"Metrics.{family}.Hogs";
        AssertFunction(prefix + ".Megabytes", $"float {prefix}.Megabytes(uint index)");
        AssertFunction(prefix + ".Gigabytes", $"float {prefix}.Gigabytes(uint index)");
    }

    [Fact]
    public void CpuCoreAndRamSlotCollections_UseFinalCollectionShape()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Cpu.Cores.Count", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Cpu.Cores.PhysicalCount", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Cpu.Sockets.Count", out _));
        AssertFunction("Metrics.Cpu.Cores.Usage", "float Metrics.Cpu.Cores.Usage(uint index)");

        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Ram.Slots.Count", out _));
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Ram.Slots.PopulatedCount", out _));
        AssertFunction("Metrics.Ram.Slots.CapacityMegabytes", "float Metrics.Ram.Slots.CapacityMegabytes(uint index)");
        AssertFunction("Metrics.Ram.Slots.CapacityGigabytes", "float Metrics.Ram.Slots.CapacityGigabytes(uint index)");
        AssertFunction("Metrics.Ram.Slots.IsPopulated", "bool Metrics.Ram.Slots.IsPopulated(uint index)");
    }

    [Theory]
    [InlineData("Metrics.Cpu.Hogs.CumulativeUsage")]
    [InlineData("Metrics.Cpu.Hogs.IndexAtUsage")]
    [InlineData("Metrics.Ram.Hogs.CumulativeUsage")]
    [InlineData("Metrics.Gpu.Hogs.IndexAtUsage")]
    [InlineData("Metrics.Vram.Hogs.CumulativeUsage")]
    public void RejectedCumulativeApi_IsAbsent(string path)
    {
        Assert.False(HlsxRuntimeMetricFunctionRegistry.TryGet(path, out _));
    }

    [Fact]
    public void NumberedHogPaths_AreAbsent()
    {
        Assert.DoesNotContain(ShaderGlobalParamRegistry.ShaderSpecs, spec => spec.ShaderPath.Contains(".Hog0", StringComparison.Ordinal));
        Assert.DoesNotContain(ShaderGlobalParamRegistry.ShaderSpecs, spec => spec.ShaderPath.Contains(".Hog15", StringComparison.Ordinal));
    }

    static void AssertFunction(string path, string signature)
    {
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet(path, out HlsxRuntimeMetricFunctionSpec spec));
        Assert.Equal(signature, spec.Signature);
        Assert.True((spec.RequiredResources & HlsxRuntimeMetricFunctionResource.ProcessHogBuffer) != 0);
    }
}
