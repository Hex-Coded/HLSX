using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxCpuCoreCBufferTests
{
    [Fact]
    public void SparseLayout_IncludesOnlyCpuVirtualCountNotDynamicArray()
    {
        string hlsl = ShaderGlobalParamRegistry.Layout.ToSparseHlsl("_Globals", 1, new[] { "_cpuVirtualCoreCount" });

        Assert.Contains("uint _cpuVirtualCoreCount", hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("_cpuCoreUsage", hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("StructuredBuffer", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void SparseLayout_IncludesOnlyRamSlotCountNotDynamicArray()
    {
        string hlsl = ShaderGlobalParamRegistry.Layout.ToSparseHlsl("_Globals", 1, new[] { "_ramSlotCount" });

        Assert.Contains("uint _ramSlotCount", hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("_ramSlotCapacity", hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("StructuredBuffer", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimeFunctionTransform_OwnsDynamicCollectionDeclaration()
    {
        string rewritten = HlsxRuntimeMetricFunctionTransform.Rewrite(
            "float x = Metrics.Cpu.Cores.Usage(0u) + Metrics.Ram.Slots.CapacityMegabytes(0u);",
            out bool used);

        Assert.True(used);
        Assert.Contains($"StructuredBuffer<uint4> {HlsxRuntimeHogLayout.BufferName} : register(t{HlsxRuntimeHogLayout.BufferTextureSlot});", rewritten, StringComparison.Ordinal);
    }
}
