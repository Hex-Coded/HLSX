using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxRamSlotMetricContractTests
{
    [Fact]
    public void Registry_ContainsFinalRamSlotScalarContract()
    {
        Assert.Equal(GlobalParamId.RamSlotCount, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Ram.Slots.Count"));
        Assert.Equal(GlobalParamId.RamPopulatedSlotCount, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Ram.Slots.PopulatedCount"));
        Assert.Equal(GlobalParamId.RamInstalledSlotMask, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Ram.Slots.InstalledSlotMask"));

        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Ram.Slots.InstalledSlotMask", out GlobalParamSpec mask));
        Assert.Equal("uint", mask.HlslType);
        Assert.Equal(HlsxValueDomain.BitMask, mask.ValueDomain);

        Assert.Equal(GlobalParamId.None, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Ram.SlotCount"));
        Assert.Equal(GlobalParamId.None, ShaderGlobalParamRegistry.ResolveShaderPath("Metrics.Ram.InstalledSlotMask"));
    }

    [Fact]
    public void SlotCapacity_RewritesToStructuredBufferBoundedHelper()
    {
        const string source = "float value = Metrics.Ram.Slots.CapacityMegabytes(index);";

        string rewritten = HlsxRuntimeMetricFunctionTransform.Rewrite(source, out bool used);

        Assert.True(used);
        Assert.Contains("Hlsx_Ram_Slots_CapacityMegabytes(index)", rewritten, StringComparison.Ordinal);
        Assert.Contains("index >= _ramSlotCount", rewritten, StringComparison.Ordinal);
        Assert.Contains($"{HlsxRuntimeHogLayout.BufferName}[{HlsxRuntimeHogLayout.RamSlotOffset}u + index]", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void SlotFunctions_RequestRamFamilySlotCountAndCollectionTransport()
    {
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(
            "float value = Metrics.Ram.Slots.CapacityMegabytes(2u); bool populated = Metrics.Ram.Slots.IsPopulated(2u);");

        Assert.Equal(HlsxRuntimeMetricMask.Ram | HlsxRuntimeMetricMask.ProcessHogBuffer, usage.RuntimeMetrics);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.RamSlotCount));
    }
}
